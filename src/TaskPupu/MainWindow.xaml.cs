using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GongDragDrop = GongSolutions.Wpf.DragDrop.DragDrop;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;
using TaskPupu.Views;

namespace TaskPupu
{
    public partial class MainWindow : Window
    {
        private bool _warningShown;
        private MainViewModel _subscribedViewModel;
        private AppSettings _subscribedSettings;
        private LowLevelKeyboardProc _keyboardProc;
        private IntPtr _keyboardHook;
        private const uint VkP = 0x50;
        private const int VkControl = 0x11;
        private const int VkMenu = 0x12;
        private const int WhKeyboardLl = 13;
        private const int WmKeyDown = 0x0100;
        private const int WmSysKeyDown = 0x0104;
        private TaskList _activeList;
        private bool _detailFullscreen;
        private WindowState _windowStateBeforeFullscreen;
        private bool _datePickerForSearch;
        private bool _datePickerForSubtask;
        private bool _datePickerForReminder;
        private TaskItem _reminderTarget;
        private Subtask _subtaskDueTarget;
        private bool _richEditorFullscreen;
        private bool _updatingRichTextFromEditor;
        private TaskItem _noteSyncTask;
        private WindowState _windowStateBeforeRichEditorFullscreen;
        private WindowStyle _windowStyleBeforeRichEditorFullscreen;
        private ResizeMode _resizeModeBeforeRichEditorFullscreen;
        private TaskItem _activeTask;
        private Border _activeTaskAnchor;
        private ReminderWindow _reminderWindow;
        private bool _titleBarDragArmed;
        private Point _titleBarDragStart;
        private double _taskCompletionScrollOffset = -1;
        private readonly Queue<TaskReminderEventArgs> _reminderQueue = new Queue<TaskReminderEventArgs>();

        public MainWindow()
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            UpdateWindowButtons();
            DuePicker.Confirmed += DuePickerOnConfirmed;
            DuePicker.Cleared += DuePickerOnCleared;
            DuePicker.CloseRequested += DuePickerOnCloseRequested;
            SourceInitialized += MainWindow_SourceInitialized;
            Closed += MainWindow_OnClosed;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KbdLlHookStruct
        {
            public uint VkCode;
            public uint ScanCode;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                _keyboardProc = LowLevelKeyboardProcImpl;
                _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardProc, GetModuleHandle(null), 0);
            }
            catch
            {
                _keyboardHook = IntPtr.Zero;
            }
        }

        private IntPtr LowLevelKeyboardProcImpl(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 &&
                (wParam == (IntPtr)WmKeyDown || wParam == (IntPtr)WmSysKeyDown))
            {
                var info = (KbdLlHookStruct)Marshal.PtrToStructure(lParam, typeof(KbdLlHookStruct));
                if (info.VkCode == VkP &&
                    (GetAsyncKeyState(VkControl) & 0x8000) != 0 &&
                    (GetAsyncKeyState(VkMenu) & 0x8000) != 0)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (ViewModel != null)
                        {
                            FocusWindow.ToggleMiniFor(ViewModel, this);
                        }
                    }));
                    return (IntPtr)1;
                }
            }

            return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private void MainWindow_OnClosed(object sender, EventArgs e)
        {
            try
            {
                if (_keyboardHook != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(_keyboardHook);
                    _keyboardHook = IntPtr.Zero;
                }
            }
            catch
            {
                // The hook may already be disposed.
            }
        }

        private void DuePickerOnConfirmed(object sender, DatePickerConfirmedEventArgs e)
        {            DueDatePopup.IsOpen = false;
            if (_datePickerForReminder)
            {
                var task = _reminderTarget;
                _datePickerForReminder = false;
                _reminderTarget = null;
                ViewModel?.SetTaskReminder(task, e.Date, e.Time, e.AllDay);
                return;
            }

            if (_datePickerForSubtask)
            {
                var subtask = _subtaskDueTarget;
                _datePickerForSubtask = false;
                _subtaskDueTarget = null;
                ViewModel?.SetSubtaskDue(subtask, e.Date, e.Time, e.EndDate, e.EndTime, e.AllDay, e.TimeZoneId);
                return;
            }

            if (_datePickerForSearch)
            {
                _datePickerForSearch = false;
                ViewModel?.SetSearchDateRange(e.Date, e.EndDate, e.AllDay);
                return;
            }

            ViewModel?.SetSelectedDue(e.Date, e.Time, e.EndDate, e.EndTime, e.AllDay, e.TimeZoneId);
        }

        private void DuePickerOnCleared(object sender, EventArgs e)
        {
            DueDatePopup.IsOpen = false;
            if (_datePickerForReminder)
            {
                var task = _reminderTarget;
                _datePickerForReminder = false;
                _reminderTarget = null;
                ViewModel?.SetTaskReminder(task, null, string.Empty, false);
                return;
            }

            if (_datePickerForSubtask)
            {
                var subtask = _subtaskDueTarget;
                _datePickerForSubtask = false;
                _subtaskDueTarget = null;
                ViewModel?.ClearSubtaskDue(subtask);
                return;
            }

            if (_datePickerForSearch)
            {
                _datePickerForSearch = false;
                ViewModel?.ClearSearchDate();
                return;
            }

            ViewModel?.ClearSelectedDue();
        }

        private void DuePickerOnCloseRequested(object sender, EventArgs e)
        {
            DueDatePopup.IsOpen = false;
            _datePickerForSearch = false;
            _datePickerForSubtask = false;
            _datePickerForReminder = false;
            _reminderTarget = null;
            _subtaskDueTarget = null;
        }

        private MainViewModel ViewModel => DataContext as MainViewModel;

        public void ScrollDetailToEnd()
        {
            DetailScrollViewer.ScrollToEnd();
            DetailScrollViewer.UpdateLayout();
        }

        public void RenderScreenshot(string path)
        {
            RootLayout.UpdateLayout();
            var width = Math.Max(1, (int)Math.Ceiling(RootLayout.ActualWidth));
            var height = Math.Max(1, (int)Math.Ceiling(RootLayout.ActualHeight));
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(RootLayout);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                encoder.Save(stream);
            }
        }

        private void Window_OnLoaded(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            QuickAddBox.Focus();
            if (_subscribedViewModel != null)
            {
                _subscribedViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
            }

            _subscribedViewModel = vm;
            _subscribedViewModel.PropertyChanged += ViewModelOnPropertyChanged;
            _subscribedViewModel.NewTaskPageRequested += ViewModel_NewTaskPageRequested;
            _subscribedViewModel.ReminderDue += ViewModel_ReminderDue;

            if (_subscribedSettings != null)
            {
                _subscribedSettings.PropertyChanged -= SettingsOnPropertyChanged;
            }

            _subscribedSettings = vm.Settings;
            _subscribedSettings.PropertyChanged += SettingsOnPropertyChanged;
            ApplyRailSettings();
            // 清单：行边缘排序 / 行中部建文件夹 / 标题归入或移出；标签与过滤器：上下排序。
            GongDragDrop.SetDropHandler(ListItemsControl, new SidebarDropHandler(SidebarDragKind.Lists));
            GongDragDrop.SetDropHandler(TagItemsControl, new SidebarDropHandler(SidebarDragKind.Tags));
            GongDragDrop.SetDropHandler(FilterItemsControl, new SidebarDropHandler(SidebarDragKind.Filters));
            LoadSelectedRichText();
            ShowDetailPage(false);

            if (!_warningShown && !string.IsNullOrWhiteSpace(vm.InitialWarning))
            {
                _warningShown = true;
                Dispatcher.BeginInvoke(new Action(() => vm.ShowMessage("数据恢复提醒", vm.InitialWarning)));
            }
        }

        private void ViewModel_ReminderDue(object sender, TaskReminderEventArgs e)
        {
            if (e?.Task == null)
            {
                return;
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                _reminderQueue.Enqueue(e);
                ShowNextReminder();
            }));
        }

        private void ShowNextReminder()
        {
            if (_reminderWindow != null || _reminderQueue.Count == 0)
            {
                return;
            }

            var args = _reminderQueue.Dequeue();
            var window = new ReminderWindow(
                args.Task,
                args.Profile,
                args.BackgroundPath,
                args.SoundPath,
                task => ViewModel?.SnoozeReminder(task),
                task => ViewModel?.ToggleTaskCommand.Execute(task))
            {
                Owner = this
            };
            window.Closed += (s, e) =>
            {
                _reminderWindow = null;
                ShowNextReminder();
            };
            _reminderWindow = window;
            window.Show();
        }

        private void ViewModel_NewTaskPageRequested(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                SetDetailFullscreen(true);
                SharedTaskEditorPanel.FocusTitle();
            }));
        }

        private void ViewModelOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsCalendarView) ||
                e.PropertyName == nameof(MainViewModel.IsQuadrantView))
            {
                ApplyRailSettings();
            }

            if (e.PropertyName == nameof(MainViewModel.SelectedTask))
            {
                if (DueDatePopup != null)
                {
                    DueDatePopup.IsOpen = false;
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    DetailScrollViewer.ScrollToHome();
                    LoadSelectedRichText();
                }));
            }
            else if (e.PropertyName == nameof(MainViewModel.CurrentViewTitle) ||
                     e.PropertyName == nameof(MainViewModel.IsSearchActive) ||
                     e.PropertyName == nameof(MainViewModel.ShowSearchPage) ||
                     e.PropertyName == nameof(MainViewModel.HasSearchResults))
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (e.PropertyName == nameof(MainViewModel.CurrentViewTitle) ||
                        e.PropertyName == nameof(MainViewModel.IsSearchActive) ||
                        e.PropertyName == nameof(MainViewModel.ShowSearchPage))
                    {
                        MainScrollViewer.ScrollToTop();
                    }

                    ApplySearchChrome();
                    var vm = ViewModel;
                    if (vm != null && vm.IsSearchView && string.IsNullOrEmpty(vm.SearchText) &&
                        SearchPageBox.IsVisible)
                    {
                        SearchPageBox.Focus();
                    }
                }));
            }
        }

        private void SettingsOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AppSettings.ShowRail) ||
                e.PropertyName == nameof(AppSettings.RailOnRight))
            {
                ApplyRailSettings();
            }
        }

        private void ApplyRailSettings()
        {
            if (_detailFullscreen || ViewModel == null)
            {
                return;
            }

            if (ViewModel.ShowSearchPage)
            {
                ApplySearchChrome();
                return;
            }

            SidebarLayer.Visibility = Visibility.Visible;
            SidebarNavLayer.Visibility = ViewModel.IsSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
            SidebarOverlay.Visibility = ViewModel.IsSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
            DetailLayer.Visibility = Visibility.Visible;
            RootLayout.ColumnDefinitions[3].Width = new GridLength(400);

            var shown = ViewModel.Settings.ShowRail;
            var onRight = ViewModel.Settings.RailOnRight;
            var sidebarWidth = ViewModel.IsSidebarCollapsed ? 0 : 250;
            RailLayer.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            RailOverlay.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

            if (!shown)
            {
                RestoreRailToSidebar();
                GlobalRailHost.Visibility = Visibility.Collapsed;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(sidebarWidth);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(0);
                SidebarLayer.Visibility = ViewModel.IsSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
                SidebarComposite.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                SidebarComposite.ColumnDefinitions[1].Width = new GridLength(0);
                Grid.SetColumn(SidebarNavLayer, 0);
                Grid.SetColumn(SidebarOverlay, 0);
                ApplyWideViewSidebar();
                return;
            }

            if (onRight)
            {
                AttachRailToGlobalHost();
                GlobalRailHost.Visibility = Visibility.Visible;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(sidebarWidth);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(62);
                SidebarComposite.ColumnDefinitions[0].Width = new GridLength(0);
                SidebarComposite.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
                Grid.SetColumn(SidebarNavLayer, 1);
                Grid.SetColumn(SidebarOverlay, 1);
                RailOverlay.Visibility = Visibility.Collapsed;
            }
            else
            {
                RestoreRailToSidebar();
                GlobalRailHost.Visibility = Visibility.Collapsed;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(62);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(sidebarWidth);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(0);
                SidebarComposite.ColumnDefinitions[0].Width = new GridLength(62);
                SidebarComposite.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
                Grid.SetColumn(RailLayer, 0);
                Grid.SetColumn(RailOverlay, 0);
                Grid.SetColumn(SidebarNavLayer, 1);
                Grid.SetColumn(SidebarOverlay, 1);
                Panel.SetZIndex(RailOverlay, 0);
                Panel.SetZIndex(RailLayer, 20);
                RailLayer.IsHitTestVisible = true;
            }

            ApplyWideViewSidebar();
        }

        private void ApplyWideViewSidebar()
        {
            if (ViewModel == null)
            {
                return;
            }

            if (!ViewModel.IsCalendarView && !ViewModel.IsQuadrantView)
            {
                return;
            }

            SidebarNavLayer.Visibility = Visibility.Collapsed;
            SidebarOverlay.Visibility = Visibility.Collapsed;
            RootLayout.ColumnDefinitions[1].Width = new GridLength(0);

            if (ViewModel.Settings.ShowRail && !ViewModel.Settings.RailOnRight)
            {
                SidebarLayer.Visibility = Visibility.Visible;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(62);
                SidebarComposite.ColumnDefinitions[0].Width = new GridLength(62);
                SidebarComposite.ColumnDefinitions[1].Width = new GridLength(0);
            }
            else
            {
                SidebarLayer.Visibility = Visibility.Collapsed;
            }
        }

        private void AttachRailToGlobalHost()
        {
            if (GlobalRailHost.Content == RailLayer)
            {
                return;
            }

            if (RailLayer.Parent is Panel parent)
            {
                parent.Children.Remove(RailLayer);
            }

            GlobalRailHost.Content = RailLayer;
        }

        private void RestoreRailToSidebar()
        {
            if (GlobalRailHost.Content != RailLayer)
            {
                return;
            }

            GlobalRailHost.Content = null;
            if (!SidebarComposite.Children.Contains(RailLayer))
            {
                SidebarComposite.Children.Add(RailLayer);
            }

            Grid.SetColumn(RailLayer, 0);
            Panel.SetZIndex(RailOverlay, 0);
            Panel.SetZIndex(RailLayer, 20);
            RailLayer.IsHitTestVisible = true;
        }

        private void ApplySearchChrome()
        {
            var vm = ViewModel;
            if (vm == null || _detailFullscreen)
            {
                return;
            }

            if (!vm.ShowSearchPage)
            {
                ApplyRailSettings();
                return;
            }

            SidebarNavLayer.Visibility = Visibility.Collapsed;
            SidebarOverlay.Visibility = Visibility.Collapsed;
            // The search page is a full-width result list. Do not mount the
            // task editor beside it; clicking a result navigates to the task.
            DetailLayer.Visibility = Visibility.Collapsed;
            RootLayout.ColumnDefinitions[3].Width = new GridLength(0);

            var railShown = vm.Settings.ShowRail;
            RailLayer.Visibility = railShown ? Visibility.Visible : Visibility.Collapsed;
            RailOverlay.Visibility = railShown ? Visibility.Visible : Visibility.Collapsed;

            if (!railShown)
            {
                RestoreRailToSidebar();
                GlobalRailHost.Visibility = Visibility.Collapsed;
                SidebarLayer.Visibility = Visibility.Collapsed;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(0);
                return;
            }

            if (vm.Settings.RailOnRight)
            {
                AttachRailToGlobalHost();
                GlobalRailHost.Visibility = Visibility.Visible;
                SidebarLayer.Visibility = Visibility.Collapsed;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(62);
            }
            else
            {
                RestoreRailToSidebar();
                GlobalRailHost.Visibility = Visibility.Collapsed;
                SidebarLayer.Visibility = Visibility.Visible;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(62);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(0);
                SidebarComposite.ColumnDefinitions[0].Width = new GridLength(62);
                SidebarComposite.ColumnDefinitions[1].Width = new GridLength(0);
                Grid.SetColumn(RailLayer, 0);
                Grid.SetColumn(RailOverlay, 0);
            }
        }

        private void Window_OnStateChanged(object sender, EventArgs e)
        {
            UpdateWindowButtons();
        }

        private void UpdateWindowButtons()
        {
            if (MaximizeButton == null)
            {
                return;
            }

            var maximized = WindowState == WindowState.Maximized;
            MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
            MaximizeButton.ToolTip = maximized ? "还原" : "最大化";
            AutomationProperties.SetName(MaximizeButton, maximized ? "还原窗口" : "最大化窗口");
        }

        private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || IsInteractiveElement(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                e.Handled = true;
                return;
            }

            _titleBarDragStart = PointToScreen(e.GetPosition(this));
            _titleBarDragArmed = true;
        }

        private void TitleBar_OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!_titleBarDragArmed || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var current = PointToScreen(e.GetPosition(this));
            if (Math.Abs(current.X - _titleBarDragStart.X) < 4 &&
                Math.Abs(current.Y - _titleBarDragStart.Y) < 4)
            {
                return;
            }

            _titleBarDragArmed = false;
            try
            {
                if (WindowState == WindowState.Maximized)
                {
                    var point = e.GetPosition(this);
                    var widthRatio = Math.Max(0.1, Math.Min(0.9, point.X / Math.Max(1, ActualWidth)));
                    WindowState = WindowState.Normal;
                    Left = current.X - Width * widthRatio;
                    Top = current.Y - Math.Max(0, point.Y);
                }

                DragMove();
            }
            catch
            {
                // The mouse may be released before DragMove starts.
            }
        }

        private void TitleBar_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _titleBarDragArmed = false;
        }

        private static bool IsInteractiveElement(DependencyObject source)
        {
            while (source != null)
            {
                if (source is ButtonBase || source is TextBoxBase || source is ComboBox)
                {
                    return true;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return false;
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void MinimizeWindowOnClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaximizeWindowOnClick(object sender, RoutedEventArgs e)
        {
            ToggleMaximize();
        }

        private void CloseWindowOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            if (vm.IsFileBusy)
            {
                e.Cancel = true;
                vm.ShowMessage("文件操作进行中", "文件操作还没有完成，请稍等片刻再关闭窗口。");
                return;
            }

            if (DueDatePopup != null)
            {
                DueDatePopup.IsOpen = false;
            }

            if (_subscribedViewModel != null)
            {
                _subscribedViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
                _subscribedViewModel.NewTaskPageRequested -= ViewModel_NewTaskPageRequested;
                _subscribedViewModel.ReminderDue -= ViewModel_ReminderDue;
                _subscribedViewModel = null;
            }

            if (_subscribedSettings != null)
            {
                _subscribedSettings.PropertyChanged -= SettingsOnPropertyChanged;
                _subscribedSettings = null;
            }

            var bounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height)
                : RestoreBounds;
            vm.SaveWindowSize(
                double.IsNaN(bounds.Width) || bounds.Width <= 0 ? Width : bounds.Width,
                double.IsNaN(bounds.Height) || bounds.Height <= 0 ? Height : bounds.Height);
            vm.SaveNow();
            vm.Dispose();
        }

        private void Window_OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            var focused = Keyboard.FocusedElement as DependencyObject;
            var editingText = IsTextEditing(focused);
            var settings = vm.Settings;

            if (MatchesShortcut(settings.ShortcutNewTask, e))
            {
                QuickAddBox.Focus();
                e.Handled = true;
                return;
            }

            if (MatchesShortcut(settings.ShortcutSearch, e))
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                return;
            }

            if (MatchesShortcut(settings.ShortcutToday, e))
            {
                vm.NavigateKindCommand.Execute(TaskViewKind.Today);
                e.Handled = true;
                return;
            }

            if (MatchesShortcut(settings.ShortcutToggleSidebar, e))
            {
                ToggleSidebarOnClick(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Key == Key.S)
                {
                    vm.SaveNow();
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.Z && !editingText)
                {
                    if (vm.UndoCommand.CanExecute(null))
                    {
                        vm.UndoCommand.Execute(null);
                    }

                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Escape)
            {
                if (_richEditorFullscreen)
                {
                    SetRichEditorFullscreen(false);
                    e.Handled = true;
                    return;
                }

                if (_detailFullscreen)
                {
                    SetDetailFullscreen(false);
                    e.Handled = true;
                    return;
                }

                if (vm.IsSearchActive || !string.IsNullOrWhiteSpace(vm.SearchText))
                {
                    vm.ClearSearchCommand.Execute(null);
                    e.Handled = true;
                }
                else if (SearchBox != null && SearchBox.IsKeyboardFocusWithin)
                {
                    Keyboard.ClearFocus();
                    e.Handled = true;
                }

                return;
            }

            if (Keyboard.Modifiers == ModifierKeys.Alt && (e.Key == Key.Up || e.Key == Key.Down))
            {
                var task = FindTask(focused) ?? vm.SelectedTask;
                if (task != null && vm.CanReorder)
                {
                    vm.MoveTask(task, e.Key == Key.Up ? -1 : 1);
                    e.Handled = true;
                }

                return;
            }

            if (editingText || Keyboard.Modifiers != ModifierKeys.None)
            {
                return;
            }

            if (e.Key == Key.F11)
            {
                if (!_richEditorFullscreen)
                {
                    SetDetailFullscreen(!_detailFullscreen);
                }

                e.Handled = true;
            }
            else if (e.Key == Key.N)
            {
                FocusQuickAdd();
                e.Handled = true;
            }
            else if (e.Key == Key.OemQuestion || e.Key == Key.Divide)
            {
                FocusSearch();
                e.Handled = true;
            }
        }

        private void QuickAdd_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
            {
                return;
            }

            var vm = ViewModel;
            if (vm != null && vm.AddTaskCommand.CanExecute(null))
            {
                vm.AddTaskCommand.Execute(null);
                e.Handled = true;
            }
        }

        private void SubtaskInput_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
            {
                return;
            }

            var vm = ViewModel;
            if (vm != null && vm.AddSubtaskCommand.CanExecute(null))
            {
                vm.AddSubtaskCommand.Execute(null);
                e.Handled = true;
            }
        }

        private void FocusQuickAddOnClick(object sender, RoutedEventArgs e)
        {
            FocusQuickAdd();
        }

        private void FocusQuickAdd()
        {
            var vm = ViewModel;
            if (vm != null && !vm.ShowQuickAdd)
            {
                vm.NavigateTo(TaskViewKind.All, null);
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (QuickAddBox.IsVisible)
                {
                    QuickAddBox.Focus();
                    QuickAddBox.SelectAll();
                }
            }));
        }

        private void FocusSearch()
        {
            var vm = ViewModel;
            if (vm != null && !vm.ShowSearchBox)
            {
                vm.NavigateTo(TaskViewKind.All, null);
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (SearchPageBox.IsVisible)
                {
                    SearchPageBox.Focus();
                    SearchPageBox.CaretIndex = SearchPageBox.Text?.Length ?? 0;
                }
                else if (SearchBox.IsVisible)
                {
                    SearchBox.Focus();
                    SearchBox.SelectAll();
                }
            }));
        }

        private void RailSearchOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.OpenSearchPage();
        }

        private void RailAddTaskOnClick(object sender, RoutedEventArgs e)
        {
            FocusQuickAdd();
        }

        private void ToggleThemeOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            vm.Settings.Theme = ThemeManager.IsDark ? ThemeMode.Light : ThemeMode.Dark;
        }

        private void FileBoxesOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                FileBoxWindow.Show(ViewModel, this);
            }
        }

        private void FlowsOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                FlowWindow.Show(ViewModel, this);
            }
        }

        private void FocusOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                FocusWindow.Show(ViewModel, this);
            }
        }

        private void RailItem_OnClick(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is RailItemViewModel item))
            {
                return;
            }

            switch ((item.Kind ?? string.Empty).ToLowerInvariant())
            {
                case "storage":
                    FileBoxesOnClick(sender, e);
                    break;
                case "flow":
                    FlowsOnClick(sender, e);
                    break;
                case "focus":
                    FocusOnClick(sender, e);
                    break;
            }
        }

        private void ToggleRichEditorFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            SetRichEditorFullscreen(!_richEditorFullscreen);
        }

        private void SetRichEditorFullscreen(bool fullscreen)
        {
            if (_richEditorFullscreen == fullscreen || DetailRichTextEditor == null)
            {
                return;
            }

            _richEditorFullscreen = fullscreen;
            if (fullscreen)
            {
                _windowStateBeforeRichEditorFullscreen = WindowState;
                _windowStyleBeforeRichEditorFullscreen = WindowStyle;
                _resizeModeBeforeRichEditorFullscreen = ResizeMode;
                if (RichEditorInlineHost.Content == DetailRichTextEditor)
                {
                    RichEditorInlineHost.Content = null;
                }

                RichEditorFullscreenHost.Content = DetailRichTextEditor;
                RichEditorFullscreenLayer.Visibility = Visibility.Visible;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
            }
            else
            {
                RichEditorFullscreenHost.Content = null;
                RichEditorInlineHost.Content = DetailRichTextEditor;
                RichEditorFullscreenLayer.Visibility = Visibility.Collapsed;
                WindowStyle = _windowStyleBeforeRichEditorFullscreen;
                ResizeMode = _resizeModeBeforeRichEditorFullscreen;
                WindowState = _windowStateBeforeRichEditorFullscreen;
            }
        }

        private void ToggleDetailFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            SetDetailFullscreen(!_detailFullscreen);
        }

        private void SetDetailFullscreen(bool fullscreen)
        {
            if (_detailFullscreen == fullscreen)
            {
                return;
            }

            _detailFullscreen = fullscreen;
            if (fullscreen)
            {
                _windowStateBeforeFullscreen = WindowState;
                SidebarLayer.Visibility = Visibility.Collapsed;
                MainLayer.Visibility = Visibility.Collapsed;
                RootLayout.ColumnDefinitions[0].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[1].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[2].Width = new GridLength(0);
                RootLayout.ColumnDefinitions[3].Width = new GridLength(1, GridUnitType.Star);
                RootLayout.ColumnDefinitions[4].Width = new GridLength(0);
                GlobalRailHost.Visibility = Visibility.Collapsed;
                WindowState = WindowState.Maximized;
                FullscreenButton.Content = "\uE73F";
                FullscreenButton.ToolTip = "退出全屏编辑";
                FullscreenButton.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, "退出全屏编辑");
            }
            else
            {
                SidebarLayer.Visibility = Visibility.Visible;
                MainLayer.Visibility = Visibility.Visible;
                RootLayout.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
                RootLayout.ColumnDefinitions[3].Width = new GridLength(400);
                ApplyRailSettings();
                WindowState = _windowStateBeforeFullscreen;
                FullscreenButton.Content = "\uE740";
                FullscreenButton.ToolTip = "全屏编辑";
                FullscreenButton.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, "全屏编辑");
            }
        }

        private void OpenQuadrantMenuOnClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.ContextMenu != null)
            {
                button.ContextMenu.PlacementTarget = button;
                button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                button.ContextMenu.IsOpen = true;
            }
        }

        private void TaskQuadrantMenuOnClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is MenuItem item) || ViewModel?.SelectedTask == null)
            {
                return;
            }

            if (Enum.TryParse(item.Tag as string, true, out TaskQuadrant quadrant))
            {
                ViewModel.SetTaskQuadrant(ViewModel.SelectedTask, quadrant);
            }
        }

        private void OpenReminderPickerOnClick(object sender, RoutedEventArgs e)
        {
            OpenReminderPickerForTask(ViewModel?.SelectedTask, sender as UIElement);
        }

        private void OpenReminderPickerForTask(TaskItem task, UIElement anchor)
        {
            if (task == null)
            {
                return;
            }

            if (anchor != null)
            {
                DueDatePopup.PlacementTarget = anchor;
            }

            _datePickerForSearch = false;
            _datePickerForSubtask = false;
            _datePickerForReminder = true;
            _reminderTarget = task;
            _subtaskDueTarget = null;
            DuePicker.SetQuickRanges(ViewModel?.Settings.QuickTimeRanges);
            DuePicker.Open(task.ReminderAt?.Date, task.ReminderAt?.ToString("HH:mm") ?? string.Empty,
                null, string.Empty, false, task.TimeZoneId);
            DueDatePopup.IsOpen = true;
        }

        private void OpenDatePickerOnClick(object sender, RoutedEventArgs e)
        {
            OpenDatePickerForTask(ViewModel?.SelectedTask, sender as UIElement);
        }

        private void OpenDatePickerForTask(TaskItem task, UIElement anchor)
        {
            if (task == null)
            {
                return;
            }

            if (anchor != null)
            {
                DueDatePopup.PlacementTarget = anchor;
            }

            _datePickerForSearch = false;
            _datePickerForSubtask = false;
            _datePickerForReminder = false;
            _reminderTarget = null;
            _subtaskDueTarget = null;
            DuePicker.SetQuickRanges(ViewModel?.Settings.QuickTimeRanges);
            DuePicker.Open(task.DueDate, task.DueTime, task.DueEndDate, task.DueEndTime, task.DueAllDay,
                task.TimeZoneId);
            DueDatePopup.IsOpen = true;
        }

        private void TaskRow_OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            var anchor = sender as Border;
            var task = anchor?.DataContext as TaskItem;
            if (task == null)
            {
                return;
            }

            _activeTask = task;
            _activeTaskAnchor = anchor;
            ViewModel?.OpenTask(task);
            if (anchor.ContextMenu == null)
            {
                return;
            }

            var typeMenu = anchor.ContextMenu.Items
                .OfType<MenuItem>()
                .FirstOrDefault(x => string.Equals(x.Tag as string, "task-type", StringComparison.Ordinal));
            if (typeMenu == null || ViewModel == null)
            {
                return;
            }

            typeMenu.Items.Clear();
            foreach (var option in ViewModel.TaskTypeOptions)
            {
                var item = new MenuItem
                {
                    Header = option.Label,
                    Tag = option.Value,
                    IsCheckable = true,
                    IsChecked = string.Equals(task.TaskType, option.Value, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += TaskMenuTypeOnClick;
                typeMenu.Items.Add(item);
            }
        }

        private void TaskMenuOpenOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.OpenTask(_activeTask);
        }

        private void TaskMenuFocusOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null && _activeTask != null)
            {
                FocusWindow.ShowForTask(ViewModel, this, _activeTask);
            }
        }

        private void TaskMenuToggleOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ToggleTaskCommand.Execute(_activeTask);
        }

        private void TaskMenuPriorityOnClick(object sender, RoutedEventArgs e)
        {
            var tag = (sender as MenuItem)?.Tag as string;
            if (!Enum.TryParse(tag, true, out TaskPriority priority))
            {
                return;
            }

            ViewModel?.SetTaskPriority(_activeTask, priority);
        }

        private void TaskMenuTypeOnClick(object sender, RoutedEventArgs e)
        {
            var value = (sender as MenuItem)?.Tag as string ?? string.Empty;
            if (!string.Equals(value, ItemType.Note, StringComparison.Ordinal))
            {
                ViewModel?.SetTaskType(_activeTask, ItemType.Task);
                return;
            }

            if (_activeTask == null || ViewModel == null)
            {
                return;
            }

            if (MessageBox.Show(this,
                    "将任务转为笔记？转换后任务会从任务列表移入笔记模块。",
                    "转为笔记", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            var note = ViewModel.ConvertTaskToNote(_activeTask, true);
            if (note != null)
            {
                EditorWindows.ShowNote(ViewModel, note);
            }
        }

        private void TaskMenuDueOnClick(object sender, RoutedEventArgs e)
        {
            OpenDatePickerForTask(_activeTask, _activeTaskAnchor);
        }

        private void TaskMenuReminderOnClick(object sender, RoutedEventArgs e)
        {
            OpenReminderPickerForTask(_activeTask, _activeTaskAnchor);
        }

        private void TaskMenuPinOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.TogglePin(_activeTask);
        }

        private void TaskMenuDuplicateOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.DuplicateTaskCommand.Execute(_activeTask);
        }

        private void TaskMenuCopyLinkOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeTask == null)
            {
                return;
            }

            try
            {
                ClipboardLinkService.CopyTask(_activeTask);
                ViewModel?.ShowToast("任务链接已复制，粘贴到任务或笔记内容中点击即可打开。");
            }
            catch
            {
                ViewModel?.ShowToast("复制失败，剪贴板可能正被其他程序占用。");
            }
        }

        private void TaskMenuPrintOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.OpenTask(_activeTask);
            PrintCurrentTask();
        }

        private void OpenTaskEditorWindowOnClick(object sender, RoutedEventArgs e)
        {
            OpenTaskEditorWindow(ViewModel?.SelectedTask);
        }

        private void TaskMenuOpenEditorWindowOnClick(object sender, RoutedEventArgs e)
        {
            OpenTaskEditorWindow(_activeTask ?? ViewModel?.SelectedTask);
        }

        private void OpenTaskEditorWindow(TaskItem task)
        {
            if (task == null || ViewModel == null)
            {
                return;
            }

            EditorWindows.ShowTask(ViewModel, task);
        }

        private void TaskMenuDeleteOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.DeleteTaskCommand.Execute(_activeTask);
        }

        private void SubtaskDateOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = (sender as FrameworkElement)?.DataContext as Subtask;
            if (subtask == null)
            {
                return;
            }

            if (sender is UIElement anchor)
            {
                DueDatePopup.PlacementTarget = anchor;
            }

            _datePickerForSearch = false;
            _datePickerForSubtask = true;
            _datePickerForReminder = false;
            _reminderTarget = null;
            _subtaskDueTarget = subtask;
            DuePicker.SetQuickRanges(ViewModel?.Settings.QuickTimeRanges);
            DuePicker.Open(subtask.DueDate, subtask.DueTime, subtask.DueEndDate,
                subtask.DueEndTime, subtask.DueAllDay, subtask.TimeZoneId);
            DueDatePopup.IsOpen = true;
        }

        private void OpenSearchListFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "list");
        }

        private void OpenSearchTagFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "tag");
        }

        private void OpenSearchTypeFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "type");
        }

        private void OpenSearchFileTypeFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "filetype");
        }

        private void OpenSearchStatusFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "status");
        }

        private void OpenSearchFilterMenu(object sender, string kind)
        {
            var vm = ViewModel;
            if (vm == null || !(sender is Button button))
            {
                return;
            }

            IEnumerable<SearchFilterOption> options;
            string current;
            switch (kind)
            {
                case "list":
                    options = vm.SearchListOptions;
                    current = vm.SelectedSearchList;
                    break;
                case "tag":
                    options = vm.SearchTagOptions;
                    current = vm.SelectedSearchTag;
                    break;
                case "type":
                    options = vm.SearchTypeOptions;
                    current = vm.SelectedSearchType;
                    break;
                case "filetype":
                    options = vm.SearchFileTypeOptions;
                    current = vm.SelectedSearchFileType;
                    break;
                default:
                    options = vm.SearchStatusOptions;
                    current = vm.SelectedSearchStatus;
                    break;
            }

            var menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                MinWidth = Math.Max(140, button.ActualWidth > 0 ? button.ActualWidth : 140)
            };
            foreach (var option in options)
            {
                var item = new MenuItem
                {
                    Header = option.Label,
                    IsCheckable = true,
                    IsChecked = string.Equals(option.Value, current, StringComparison.OrdinalIgnoreCase)
                };
                var selected = option.Value;
                item.Click += (s, args) =>
                {
                    switch (kind)
                    {
                        case "list":
                            vm.SelectedSearchList = selected;
                            break;
                        case "tag":
                            vm.SelectedSearchTag = selected;
                            break;
                        case "type":
                            vm.SelectedSearchType = selected;
                            break;
                        case "filetype":
                            vm.SelectedSearchFileType = selected;
                            break;
                        default:
                            vm.SelectedSearchStatus = selected;
                            break;
                    }
                };
                menu.Items.Add(item);
            }

            button.ContextMenu = menu;
            menu.IsOpen = true;
        }

        private void OpenSearchDatePickerOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            if (sender is UIElement anchor)
            {
                DueDatePopup.PlacementTarget = anchor;
            }

            _datePickerForSearch = true;
            _datePickerForSubtask = false;
            _datePickerForReminder = false;
            _reminderTarget = null;
            _subtaskDueTarget = null;
            DuePicker.SetQuickRanges(vm.Settings.QuickTimeRanges);
            DuePicker.Open(vm.SearchDateStart, "09:00", vm.SearchDateEnd, "10:00", vm.SearchDateAllDay);
            DueDatePopup.IsOpen = true;
        }

        private void HeaderMenuButtonOnClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.ContextMenu != null)
            {
                button.ContextMenu.PlacementTarget = button;
                button.ContextMenu.Placement = PlacementMode.Bottom;
                button.ContextMenu.IsOpen = true;
                e.Handled = true;
            }
        }

        private void SortMenuItemOnClick(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;
            var vm = ViewModel;
            if (item?.Tag != null && vm != null &&
                Enum.TryParse<SortMode>(item.Tag.ToString(), out var sort))
            {
                vm.SetSortMode(sort);
            }
        }

        private void FilterMenuItemOnClick(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;
            var vm = ViewModel;
            if (item?.Tag != null && vm != null &&
                Enum.TryParse<StatusFilter>(item.Tag.ToString(), out var status))
            {
                vm.SetStatusFilter(status);
            }
        }

        private void MoreMenuAddListOnClick(object sender, RoutedEventArgs e)
        {
            AddListOnClick(sender, e);
        }

        private void MoreMenuClearCompletedOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ClearCompleted();
        }

        private void MoreMenuOpenDataFolderOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.OpenDataFolderCommand.Execute(null);
        }

        private void MoreMenuSettingsOnClick(object sender, RoutedEventArgs e)
        {
            SettingsOnClick(sender, e);
        }

        private void DetailRichTextEditor_OnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            _updatingRichTextFromEditor = true;
            try
            {
                ViewModel?.UpdateSelectedTaskRichText(e.Html, e.Text);
            }
            finally
            {
                _updatingRichTextFromEditor = false;
            }
        }

        private void NoteSyncTaskOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_updatingRichTextFromEditor ||
                e.PropertyName != nameof(TaskItem.NotesHtml) ||
                !ReferenceEquals(sender, ViewModel?.SelectedTask) ||
                DetailRichTextEditor == null ||
                DetailRichTextEditor.IsKeyboardFocusWithin)
            {
                return;
            }

            var task = sender as TaskItem;
            if (task != null)
            {
                DetailRichTextEditor.LoadContent(task.NotesHtml, task.Notes);
            }
        }

        private void ShowDetailInfoOnClick(object sender, RoutedEventArgs e)
        {
            ShowDetailPage(true);
        }

        private void ShowDetailDetailsOnClick(object sender, RoutedEventArgs e)
        {
            ShowDetailPage(false);
        }

        private void ShowDetailPage(bool showInfo)
        {
            var infoVisibility = showInfo ? Visibility.Visible : Visibility.Collapsed;
            var detailVisibility = showInfo ? Visibility.Collapsed : Visibility.Visible;
            foreach (var element in new FrameworkElement[]
                     {
                         DetailMetaPanel, DetailTypePanel, DetailDuePanel,
                         DetailDueQuickPanel, DetailReminderPanel, DetailTagsPanel
                     })
            {
                if (element != null)
                {
                    element.Visibility = infoVisibility;
                }
            }

            var settings = ViewModel?.Settings;
            if (DetailNotesGroup != null)
            {
                DetailNotesGroup.Visibility = detailVisibility == Visibility.Visible &&
                                              (settings?.ShowDetailNotes ?? true)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            if (DetailSubtasksGroup != null)
            {
                DetailSubtasksGroup.Visibility = detailVisibility == Visibility.Visible &&
                                                 (settings?.ShowDetailSubtasks ?? true)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            if (DetailAttachmentsGroup != null)
            {
                DetailAttachmentsGroup.Visibility = detailVisibility == Visibility.Visible &&
                                                    (settings?.ShowDetailAttachments ?? true)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            DetailScrollViewer.ScrollToTop();
        }

        private void LoadSelectedRichText()
        {
            if (DetailRichTextEditor == null)
            {
                return;
            }

            var task = ViewModel?.SelectedTask;
            if (!ReferenceEquals(_noteSyncTask, task))
            {
                if (_noteSyncTask != null)
                {
                    _noteSyncTask.PropertyChanged -= NoteSyncTaskOnPropertyChanged;
                }

                _noteSyncTask = task;
                if (_noteSyncTask != null)
                {
                    _noteSyncTask.PropertyChanged += NoteSyncTaskOnPropertyChanged;
                }
            }

            DetailRichTextEditor.LoadContent(task?.NotesHtml, task?.Notes);
        }

        private void DetailMenuButtonOnClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.ContextMenu != null)
            {
                button.ContextMenu.PlacementTarget = button;
                button.ContextMenu.Placement = PlacementMode.Bottom;
                button.ContextMenu.IsOpen = true;
                e.Handled = true;
            }
        }

        private void DetailMenuFocusSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                SubtaskInput.BringIntoView();
                SubtaskInput.Focus();
            }));
        }

        private void DetailMenuFocusTagsOnClick(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                TagsBox.BringIntoView();
                TagsBox.Focus();
                TagsBox.SelectAll();
            }));
        }

        private void DetailMenuPrintOnClick(object sender, RoutedEventArgs e)
        {
            PrintCurrentTask();
        }

        private void PrintCurrentTask()
        {
            var vm = ViewModel;
            var task = vm?.SelectedTask;
            if (task == null)
            {
                return;
            }

            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var document = new FlowDocument
            {
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                PagePadding = new Thickness(48)
            };
            document.Blocks.Add(new Paragraph(new Run(task.Title))
            {
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            });
            if (!string.IsNullOrWhiteSpace(task.DetailDueLabel))
            {
                document.Blocks.Add(new Paragraph(new Run("截止：" + task.DetailDueLabel)) { Margin = new Thickness(0, 0, 0, 6) });
            }

            if (!string.IsNullOrWhiteSpace(task.TagsText))
            {
                document.Blocks.Add(new Paragraph(new Run("标签：" + task.TagsText)) { Margin = new Thickness(0, 0, 0, 6) });
            }

            if (!string.IsNullOrWhiteSpace(task.Notes))
            {
                document.Blocks.Add(new Paragraph(new Run(task.Notes)) { Margin = new Thickness(0, 12, 0, 8) });
            }

            if (task.Subtasks.Count > 0)
            {
                document.Blocks.Add(new Paragraph(new Run("子任务")) { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) });
                foreach (var subtask in task.Subtasks)
                {
                    document.Blocks.Add(new Paragraph(new Run((subtask.IsDone ? "☑ " : "☐ ") + subtask.Title)) { Margin = new Thickness(0, 0, 0, 3) });
                }
            }

            if (task.Attachments.Count > 0)
            {
                document.Blocks.Add(new Paragraph(new Run("相关文件")) { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) });
                foreach (var attachment in task.Attachments)
                {
                    document.Blocks.Add(new Paragraph(new Run("• " + attachment.OriginalName + " (" + attachment.SizeLabel + ")")) { Margin = new Thickness(0, 0, 0, 3) });
                }
            }

            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "任务噗噗 - " + task.Title);
        }

        private void AddFilterOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            var dialog = new FilterBuilderDialog(
                null,
                vm.GetKnownTags(),
                vm.ListChoices,
                vm.TaskTypeOptions.Select(x => x.Value),
                name => vm.ValidateFilterName(name),
                vm.CountFilter)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                vm.SaveCustomFilter(null, dialog.FilterName, new string[0], dialog.MatchAll,
                    null, dialog.Conditions, dialog.UseAdvanced);
            }
        }

        private void EditFilterOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            var item = (sender as FrameworkElement)?.DataContext as FilterNavItem;
            if (vm == null || item?.CustomFilterId == null)
            {
                return;
            }

            var definition = vm.TaskFilters.FirstOrDefault(x => x.Id == item.CustomFilterId.Value);
            if (definition == null)
            {
                return;
            }

            var dialog = new FilterBuilderDialog(
                definition,
                vm.GetKnownTags(),
                vm.ListChoices,
                vm.TaskTypeOptions.Select(x => x.Value),
                name => vm.ValidateFilterName(name, definition),
                vm.CountFilter)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            if (dialog.DeleteRequested)
            {
                vm.DeleteCustomFilter(definition);
            }
            else
            {
                vm.SaveCustomFilter(definition, dialog.FilterName, new string[0], dialog.MatchAll,
                    definition.SearchText, dialog.Conditions, dialog.UseAdvanced);
            }
        }

        private void SaveSearchFilterOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null || !vm.IsSearchActive)
            {
                return;
            }

            var dialog = new FilterEditDialog(
                "保存搜索为过滤器",
                "搜索：" + vm.SearchText,
                vm.GetKnownTags(),
                null,
                false,
                name => vm.ValidateFilterName(name),
                false,
                vm.SearchText)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                vm.SaveCustomFilter(null, dialog.FilterName, dialog.SelectedTags, dialog.MatchAll,
                    dialog.FilterSearchText);
            }
        }

        private void ListMoreOnClick(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            _activeList = button?.DataContext as TaskList;
            var grid = button?.Parent as Grid ?? FindAncestor<Grid>(button);
            if (grid?.ContextMenu == null)
            {
                return;
            }

            grid.ContextMenu.PlacementTarget = button;
            grid.ContextMenu.Placement = PlacementMode.Bottom;
            grid.ContextMenu.IsOpen = true;
            e.Handled = true;
        }

        private void ListRow_OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            _activeList = (sender as FrameworkElement)?.DataContext as TaskList;
        }

        private void ListMenuEditOnClick(object sender, RoutedEventArgs e)
        {
            EditList(_activeList);
        }

        private void ListMenuPinOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.TogglePinList(_activeList);
        }

        private void ListMenuDuplicateOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.DuplicateList(_activeList);
        }

        private void ListMenuShareOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ShareList(_activeList);
        }

        private void ListMenuOpenWindowOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null || _activeList == null)
            {
                return;
            }

            try
            {
                var window = new ListViewerWindow(vm, _activeList)
                {
                    Owner = this
                };
                window.Show();
                window.Activate();
            }
            catch (Exception ex)
            {
                vm.ShowMessage("无法打开清单窗口", ex.Message);
            }
        }

        private static string FolderNameFromMenu(object sender)
        {
            if (!(sender is MenuItem item) || !(item.Parent is ContextMenu menu))
            {
                return string.Empty;
            }

            return (menu.PlacementTarget as FrameworkElement)?.DataContext is CollectionViewGroup group
                ? group.Name as string ?? string.Empty
                : string.Empty;
        }

        /// <summary>底部"拖到这里移出文件夹"投放区：只处理移出。</summary>
        private void UngroupDropZone_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                GongDragDrop.SetDropHandler(element, new SidebarDropHandler(SidebarDragKind.UngroupList));
            }
        }

        private void FolderMenuRenameOnClick(object sender, RoutedEventArgs e)
        {
            var oldName = FolderNameFromMenu(sender);
            if (string.IsNullOrWhiteSpace(oldName) || ViewModel == null)
            {
                return;
            }

            var dialog = new TextInputWindow("重命名文件夹", "文件夹名称", oldName)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                ViewModel.RenameListFolder(oldName, dialog.Value);
            }
        }

        private void FolderMenuRemoveOnClick(object sender, RoutedEventArgs e)
        {
            var name = FolderNameFromMenu(sender);
            if (!string.IsNullOrWhiteSpace(name))
            {
                ViewModel?.RemoveListFolder(name);
            }
        }

        private void ListMenuJoinFolderOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeList == null)
            {
                return;
            }

            var dialog = new TextInputWindow("加入文件夹", "文件夹名称", _activeList.FolderName)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                ViewModel?.SetListFolder(_activeList, dialog.Value);
            }
        }

        private void ListMenuNewFolderOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeList == null)
            {
                return;
            }

            var dialog = new TextInputWindow("新建文件夹", "文件夹名称", string.Empty)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                ViewModel?.SetListFolder(_activeList, dialog.Value);
            }
        }

        private void ListMenuRenameFolderOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeList == null || ViewModel == null || !_activeList.HasFolder)
            {
                return;
            }

            var dialog = new TextInputWindow("重命名文件夹", "文件夹名称", _activeList.FolderName)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                ViewModel.RenameListFolder(_activeList.FolderName, dialog.Value);
            }
        }

        private void ListMenuLeaveFolderOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeList != null)
            {
                ViewModel?.RemoveListFromFolder(_activeList);
            }
        }

        private void ListMenuArchiveOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ArchiveList(_activeList);
        }

        private void ListMenuDeleteOnClick(object sender, RoutedEventArgs e)
        {
            if (_activeList != null)
            {
                ViewModel?.DeleteList(_activeList);
            }
        }

        private NotesWindow _notesWindow;

        private void OpenNotesWindowOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null)
            {
                return;
            }

            if (_notesWindow != null && _notesWindow.IsLoaded)
            {
                _notesWindow.Activate();
                return;
            }

            _notesWindow = new NotesWindow(ViewModel);
            _notesWindow.Closed += (s, args) => _notesWindow = null;
            _notesWindow.Show();
        }

        private void OpenAiTaskOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                AiTaskWindow.Show(ViewModel, this);
            }
        }

        private void NoteButtonOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null || !(sender is Button button))
            {
                return;
            }

            var menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = PlacementMode.Bottom
            };
            if (vm.NoteTemplates == null || vm.NoteTemplates.Count == 0)
            {
                var empty = new MenuItem { Header = "新建空白笔记" };
                empty.Click += (s, args) => vm.CreateNoteFromTemplate(null);
                menu.Items.Add(empty);
            }
            else
            {
                foreach (var template in vm.NoteTemplates)
                {
                    var item = new MenuItem
                    {
                        Header = template.Name,
                        ToolTip = template.Title
                    };
                    var captured = template;
                    item.Click += (s, args) => vm.CreateNoteFromTemplate(captured);
                    menu.Items.Add(item);
                }
            }

            menu.IsOpen = true;
        }

        private void SubtaskItemsControl_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is ItemsControl control)
            {
                GongDragDrop.SetDropHandler(control, SubtaskDropHandler.Instance);
            }
        }

        private static Subtask SubtaskFromMenu(object sender)
        {
            if (!(sender is MenuItem item) || !(item.Parent is ContextMenu menu))
            {
                return null;
            }

            return (menu.PlacementTarget as FrameworkElement)?.DataContext as Subtask;
        }

        private void AddNestedSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var parent = SubtaskFromMenu(sender);
            var vm = ViewModel;
            if (parent == null || vm == null)
            {
                return;
            }

            var dialog = new TextInputWindow("添加下一级子任务", "子任务标题")
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                parent.Children.Add(new Subtask { Title = dialog.Value });
                vm.NotifySubtaskOrderChanged();
            }
        }

        private void LinkSubtaskTaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = SubtaskFromMenu(sender);
            var vm = ViewModel;
            if (subtask == null || vm == null)
            {
                return;
            }

            var dialog = new TaskPickerWindow(vm.Tasks, vm.SelectedTask?.Id)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true && dialog.SelectedTask != null)
            {
                subtask.LinkedTaskId = dialog.SelectedTask.Id;
                subtask.LinkedTaskTitle = dialog.SelectedTask.Title;
                vm.NotifySubtaskOrderChanged();
            }
        }

        private void UnlinkSubtaskTaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = SubtaskFromMenu(sender);
            if (subtask == null)
            {
                return;
            }

            subtask.LinkedTaskId = null;
            subtask.LinkedTaskTitle = string.Empty;
            ViewModel?.NotifySubtaskOrderChanged();
        }

        private void OpenSubtaskLinkedTaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = (sender as FrameworkElement)?.DataContext as Subtask;
            var vm = ViewModel;
            if (subtask?.LinkedTaskId == null || vm == null)
            {
                return;
            }

            var task = vm.Tasks.FirstOrDefault(x => x.Id == subtask.LinkedTaskId.Value);
            if (task != null)
            {
                vm.OpenTask(task);
            }

            e.Handled = true;
        }

        private void DeleteSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = sender is MenuItem ? SubtaskFromMenu(sender)
                : (sender as FrameworkElement)?.DataContext as Subtask;
            var task = ViewModel?.SelectedTask;
            if (subtask == null || task == null)
            {
                return;
            }

            if (RemoveSubtask(task.Subtasks, subtask))
            {
                ViewModel.NotifySubtaskOrderChanged();
            }

            e.Handled = true;
        }

        private static bool RemoveSubtask(IList<Subtask> collection, Subtask target)
        {
            foreach (var item in collection.ToList())
            {
                if (ReferenceEquals(item, target))
                {
                    collection.Remove(item);
                    return true;
                }

                if (RemoveSubtask(item.Children, target))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesShortcut(string text, KeyEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            try
            {
                var converter = new KeyGestureConverter();
                if (converter.ConvertFromString(text.Trim()) is KeyGesture gesture)
                {
                    return gesture.Key == e.Key && gesture.Modifiers == Keyboard.Modifiers;
                }
            }
            catch
            {
            }

            return false;
        }

        private void ToggleSidebarOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null)
            {
                return;
            }

            ViewModel.IsSidebarCollapsed = !ViewModel.IsSidebarCollapsed;
            ApplyRailSettings();
        }

        private void ToggleListsSectionOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null) ViewModel.IsListsExpanded = !ViewModel.IsListsExpanded;
        }

        private void ToggleNotesSectionOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null) ViewModel.IsNotesExpanded = !ViewModel.IsNotesExpanded;
        }

        private void ToggleTagsSectionOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null) ViewModel.IsTagsExpanded = !ViewModel.IsTagsExpanded;
        }

        private void ToggleFiltersSectionOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null) ViewModel.IsFiltersExpanded = !ViewModel.IsFiltersExpanded;
        }

        private void AddListOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null) return;

            var dialog = new ListEditDialog(
                "新建清单",
                string.Empty,
                "#E8663C",
                name => vm.ValidateListName(name),
                false)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                vm.AddList(dialog.ListName, dialog.SelectedColor);
            }
        }

        private void EditListOnClick(object sender, RoutedEventArgs e)
        {
            EditList((sender as FrameworkElement)?.DataContext as TaskList);
        }

        private void EditList(TaskList list)
        {
            var vm = ViewModel;
            if (vm == null || list == null) return;

            var dialog = new ListEditDialog(
                "编辑清单",
                list.Name,
                list.Color,
                name => vm.ValidateListName(name, list),
                true)
            {
                Owner = this
            };

            var result = dialog.ShowDialog();
            if (result == true)
            {
                vm.UpdateList(list, dialog.ListName, dialog.SelectedColor);
            }
            else if (dialog.DeleteRequested)
            {
                vm.DeleteList(list);
            }
        }

        private void ChooseAvatarOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ChooseAvatarCommand.Execute(null);
        }

        private void ResetAvatarOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.ResetAvatarCommand.Execute(null);
        }

        private void SettingsOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null) return;
            var window = new SettingsWindow(vm) { Owner = this };
            window.ShowDialog();
            vm.SaveNow();
        }

        private void CloseDetailOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.CloseDetail();
        }

        private void DetailBackdrop_OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            ViewModel?.CloseDetail();
        }

        private void TaskMoreOnClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || button.ContextMenu == null)
            {
                return;
            }

            var task = button.DataContext as TaskItem;
            var menu = button.ContextMenu;
            menu.DataContext = task;
            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                item.DataContext = task;
            }

            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void TaskMenuOpen_OnClick(object sender, RoutedEventArgs e)
        {
            var task = GetMenuTask(sender);
            ViewModel?.OpenTask(task);
        }

        private async void TaskMenuAttach_OnClick(object sender, RoutedEventArgs e)
        {
            var task = GetMenuTask(sender);
            var vm = ViewModel;
            if (task == null || vm == null) return;
            await vm.PickAndAttachToTaskAsync(task, AttachmentMode.Copied);
        }

        private void TaskMenuFolder_OnClick(object sender, RoutedEventArgs e)
        {
            var task = GetMenuTask(sender);
            ViewModel?.OpenFolderFor(task);
        }

        private void TaskMenuDelete_OnClick(object sender, RoutedEventArgs e)
        {
            var task = GetMenuTask(sender);
            ViewModel?.DeleteTask(task);
        }

        private static TaskItem GetMenuTask(object sender)
        {
            if (sender is MenuItem item)
            {
                if (item.DataContext is TaskItem task)
                {
                    return task;
                }

                if (item.Parent is ContextMenu menu && menu.DataContext is TaskItem menuTask)
                {
                    return menuTask;
                }
            }

            return null;
        }

        private void ToggleTaskSubtasksOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is TaskItem task)
            {
                task.IsSubtasksExpanded = !task.IsSubtasksExpanded;
            }

            e.Handled = true;
        }

        private void NoteRow_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
            {
                return;
            }

            var note = (sender as FrameworkElement)?.DataContext as NoteItem;
            if (note == null || ViewModel == null)
            {
                return;
            }

            ViewModel.OpenNote(note);
            EditorWindows.ShowNote(ViewModel, note);
            e.Handled = true;
        }

        private void TaskComplete_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || MainScrollViewer == null)
            {
                return;
            }

            _taskCompletionScrollOffset = MainScrollViewer.VerticalOffset;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (MainScrollViewer == null || _taskCompletionScrollOffset < 0)
                {
                    return;
                }

                MainScrollViewer.ScrollToVerticalOffset(_taskCompletionScrollOffset);
                _taskCompletionScrollOffset = -1;
            }), System.Windows.Threading.DispatcherPriority.ContextIdle);
        }

        private void TaskRow_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
            {
                return;
            }

            var source = e.OriginalSource as DependencyObject;
            if (FindAncestor<CheckBox>(source) != null)
            {
                return;
            }

            var task = (sender as FrameworkElement)?.DataContext as TaskItem;
            if (task == null || ViewModel == null)
            {
                return;
            }

            EditorWindows.ShowTask(ViewModel, task);
            e.Handled = true;
        }

        private void TaskRow_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (FindAncestor<Button>(source) != null || FindAncestor<CheckBox>(source) != null)
            {
                return;
            }

            var task = (sender as FrameworkElement)?.DataContext as TaskItem;
            if (task != null)
            {
                ViewModel?.OpenTask(task);
                e.Handled = true;
            }
        }

        private void TaskRow_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            e.Effects = DragDropEffects.Copy;
            if (sender is Border border)
            {
                border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            }

            e.Handled = true;
        }

        private void TaskRow_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.SetResourceReference(Border.BorderBrushProperty, "SoftBorderBrush");
            }
        }

        private async void TaskRow_Drop(object sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.SetResourceReference(Border.BorderBrushProperty, "SoftBorderBrush");
            }

            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            var task = (sender as FrameworkElement)?.DataContext as TaskItem;
            var vm = ViewModel;
            if (files != null && files.Length > 0 && task != null && vm != null)
            {
                e.Handled = true;
                await vm.AttachDroppedFilesAsync(task, files);
            }
        }

        private void AttachmentDrop_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            e.Effects = DragDropEffects.Copy;
            AttachmentDropZone.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            AttachmentDropZone.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            e.Handled = true;
        }

        private void AttachmentDrop_DragLeave(object sender, DragEventArgs e)
        {
            AttachmentDropZone.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
            AttachmentDropZone.SetResourceReference(Border.BackgroundProperty, "ChipBrush");
        }

        private async void AttachmentDrop_Drop(object sender, DragEventArgs e)
        {
            AttachmentDropZone.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
            AttachmentDropZone.SetResourceReference(Border.BackgroundProperty, "ChipBrush");
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            var vm = ViewModel;
            if (files != null && files.Length > 0 && vm?.SelectedTask != null)
            {
                e.Handled = true;
                await vm.AttachDroppedFilesAsync(vm.SelectedTask, files);
            }
        }

        private void AttachmentRow_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
            {
                return;
            }

            var attachment = (sender as FrameworkElement)?.DataContext as Attachment;
            var vm = ViewModel;
            if (attachment != null && vm?.SelectedTask != null)
            {
                vm.OpenAttachmentCommand.Execute(attachment);
                e.Handled = true;
            }
        }

        private static bool IsTextEditing(DependencyObject source)
        {
            return FindAncestor<TextBoxBase>(source) != null ||
                   FindAncestor<ComboBox>(source) != null ||
                   FindAncestor<PasswordBox>(source) != null;
        }

        private static TaskItem FindTask(DependencyObject source)
        {
            var element = source as FrameworkElement;
            while (element != null)
            {
                if (element.DataContext is TaskItem task)
                {
                    return task;
                }

                element = VisualTreeHelper.GetParent(element) as FrameworkElement;
            }

            return null;
        }

        private static T FindAncestor<T>(DependencyObject source) where T : DependencyObject
        {
            var current = source;
            while (current != null)
            {
                if (current is T match)
                {
                    return match;
                }

                current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}
