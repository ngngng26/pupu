using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Models;
using TaskPupu.Core.Utilities;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class FilterBuilderDialog : Window
    {
        private readonly Func<string, string> _validateName;
        private readonly Func<TaskFilterDefinition, int> _preview;
        private readonly ObservableCollection<FilterConditionRow> _rows =
            new ObservableCollection<FilterConditionRow>();
        private readonly List<ListChoice> _lists;
        private readonly List<string> _knownTags;
        private readonly List<string> _taskTypes;
        private readonly bool _editing;

        public FilterBuilderDialog(
            TaskFilterDefinition existing,
            IEnumerable<string> knownTags,
            IEnumerable<ListChoice> lists,
            IEnumerable<string> taskTypes,
            Func<string, string> validateName,
            Func<TaskFilterDefinition, int> preview)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _validateName = validateName;
            _preview = preview;
            _lists = (lists ?? Enumerable.Empty<ListChoice>()).ToList();
            _knownTags = (knownTags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            _taskTypes = (taskTypes ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            _editing = existing != null;

            Title = _editing ? "编辑过滤器" : "添加过滤器";
            HeadingText.Text = Title;
            DeleteButton.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;

            var listOptions = new List<FilterOption>
            {
                new FilterOption { Value = "all", Label = "所有" }
            };
            listOptions.AddRange(_lists.Select(x => new FilterOption
            {
                Value = x.Id == Guid.Empty ? "inbox" : x.Id.ToString("D"),
                Label = x.Name
            }));
            ListCombo.ItemsSource = listOptions;
            ListCombo.SelectedIndex = 0;

            var tagOptions = new List<FilterOption>
            {
                new FilterOption { Value = "all", Label = "所有" }
            };
            tagOptions.AddRange((knownTags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new FilterOption { Value = x, Label = x }));
            TagCombo.ItemsSource = tagOptions;
            TagCombo.SelectedIndex = 0;

            DateCombo.ItemsSource = new List<FilterOption>
            {
                new FilterOption { Value = "all", Label = "所有" },
                new FilterOption { Value = "today", Label = "今天" },
                new FilterOption { Value = "tomorrow", Label = "明天" },
                new FilterOption { Value = "week", Label = "最近7天" },
                new FilterOption { Value = "overdue", Label = "已过期" }
            };
            DateCombo.SelectedIndex = 0;

            var typeOptions = new List<FilterOption>
            {
                new FilterOption { Value = "all", Label = "所有" }
            };
            typeOptions.AddRange((taskTypes ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new FilterOption { Value = x, Label = x }));
            TypeCombo.ItemsSource = typeOptions;
            TypeCombo.SelectedIndex = 0;

            ConditionList.ItemsSource = _rows;
            var name = existing?.Name ?? string.Empty;
            NormalNameBox.Text = name;
            AdvancedNameBox.Text = name;
            if (_editing)
            {
                NormalContentBox.Text = existing.SearchText ?? string.Empty;
                if (existing.Conditions.Count > 0)
                {
                    AdvancedTab.IsChecked = true;
                    foreach (var condition in existing.Conditions)
                    {
                        _rows.Add(CreateConditionRow(condition.Field, condition.Operator,
                            condition.Value, condition.Value2));
                    }

                    LogicCombo.SelectedIndex = existing.MatchAll ? 0 : 1;
                }
                else if (existing.Tags.Count > 0)
                {
                    var tag = existing.Tags.FirstOrDefault(x => tagOptions.Any(y => y.Value == x));
                    if (tag != null)
                    {
                        TagCombo.SelectedValue = tag;
                    }
                }

                if (_rows.Count == 0)
                {
                    _rows.Add(CreateConditionRow());
                }
            }
            else
            {
                _rows.Add(CreateConditionRow());
            }

            Loaded += (s, e) =>
            {
                (NormalTab.IsChecked == true ? NormalNameBox : AdvancedNameBox).Focus();
            };
        }

        public string FilterName { get; private set; }
        public bool MatchAll { get; private set; }
        public bool UseAdvanced { get; private set; }
        public bool DeleteRequested { get; private set; }
        public IList<TaskFilterCondition> Conditions { get; private set; } =
            new List<TaskFilterCondition>();

        private void NormalTab_OnChecked(object sender, RoutedEventArgs e)
        {
            if (NormalPanel == null || AdvancedPanel == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(NormalNameBox.Text))
            {
                NormalNameBox.Text = AdvancedNameBox.Text;
            }

            NormalPanel.Visibility = Visibility.Visible;
            AdvancedPanel.Visibility = Visibility.Collapsed;
            PreviewText.Text = string.Empty;
        }

        private void AdvancedTab_OnChecked(object sender, RoutedEventArgs e)
        {
            if (NormalPanel == null || AdvancedPanel == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(AdvancedNameBox.Text))
            {
                AdvancedNameBox.Text = NormalNameBox.Text;
            }

            NormalPanel.Visibility = Visibility.Collapsed;
            AdvancedPanel.Visibility = Visibility.Visible;
            PreviewText.Text = string.Empty;
        }

        private void AddConditionOnClick(object sender, RoutedEventArgs e)
        {
            _rows.Add(CreateConditionRow());
        }

        private FilterConditionRow CreateConditionRow(
            TaskFilterField field = TaskFilterField.Tag,
            TaskFilterOperator op = TaskFilterOperator.Has,
            string value = "",
            string value2 = "")
        {
            return new FilterConditionRow(field, op, value, value2, _lists, _knownTags, _taskTypes);
        }

        private void RemoveConditionOnClick(object sender, RoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.Tag as FilterConditionRow;
            if (row != null)
            {
                _rows.Remove(row);
            }
        }

        private void PreviewOnClick(object sender, RoutedEventArgs e)
        {
            var definition = BuildDefinition("预览");
            var error = Validate(definition, false);
            if (!string.IsNullOrWhiteSpace(error))
            {
                PreviewText.Text = error;
                return;
            }

            var count = _preview?.Invoke(definition) ?? 0;
            PreviewText.Text = "预览：" + count + " 个任务";
        }

        private void SaveOnClick(object sender, RoutedEventArgs e)
        {
            var definition = BuildDefinition(CurrentName);
            var error = Validate(definition, true);
            if (!string.IsNullOrWhiteSpace(error))
            {
                PreviewText.Text = error;
                return;
            }

            FilterName = CurrentName.Trim();
            MatchAll = definition.MatchAll;
            UseAdvanced = definition.UseAdvanced;
            Conditions = definition.Conditions.ToList();
            DialogResult = true;
        }

        private void DeleteOnClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    this,
                    "删除过滤器不会删除任务或标签，只移除这个视图。",
                    "删除过滤器",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question) != MessageBoxResult.OK)
            {
                return;
            }

            DeleteRequested = true;
            DialogResult = true;
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private string CurrentName =>
            (AdvancedTab.IsChecked == true ? AdvancedNameBox.Text : NormalNameBox.Text) ?? string.Empty;

        private string Validate(TaskFilterDefinition definition, bool checkName)
        {
            if (checkName)
            {
                var nameError = _validateName?.Invoke(definition.Name);
                if (!string.IsNullOrWhiteSpace(nameError))
                {
                    return nameError;
                }
            }

            if (definition.Conditions.Count == 0 && string.IsNullOrWhiteSpace(definition.SearchText))
            {
                return "至少添加一个筛选条件。";
            }

            return null;
        }

        private TaskFilterDefinition BuildDefinition(string name)
        {
            var definition = new TaskFilterDefinition
            {
                Name = (name ?? string.Empty).Trim(),
                UseAdvanced = AdvancedTab.IsChecked == true
            };
            definition.Conditions = AdvancedTab.IsChecked == true
                ? BuildAdvancedConditions()
                : BuildNormalConditions();
            definition.MatchAll = AdvancedTab.IsChecked != true ||
                                  LogicCombo.SelectedIndex == 0;
            return definition;
        }

        private ObservableCollection<TaskFilterCondition> BuildNormalConditions()
        {
            var conditions = new ObservableCollection<TaskFilterCondition>();
            var list = ListCombo.SelectedValue as string;
            if (!string.IsNullOrWhiteSpace(list) && list != "all")
            {
                conditions.Add(Condition(TaskFilterField.List, TaskFilterOperator.Is, list));
            }

            var tag = TagCombo.SelectedValue as string;
            if (!string.IsNullOrWhiteSpace(tag) && tag != "all")
            {
                conditions.Add(Condition(TaskFilterField.Tag, TaskFilterOperator.Has, tag));
            }

            var date = DateCombo.SelectedValue as string;
            var today = DateTime.Today;
            if (date == "today")
            {
                conditions.Add(Condition(TaskFilterField.Date, TaskFilterOperator.On,
                    today.ToString("yyyy-MM-dd")));
            }
            else if (date == "tomorrow")
            {
                conditions.Add(Condition(TaskFilterField.Date, TaskFilterOperator.On,
                    today.AddDays(1).ToString("yyyy-MM-dd")));
            }
            else if (date == "week")
            {
                var condition = Condition(TaskFilterField.Date, TaskFilterOperator.Between,
                    today.ToString("yyyy-MM-dd"));
                condition.Value2 = today.AddDays(7).ToString("yyyy-MM-dd");
                conditions.Add(condition);
            }
            else if (date == "overdue")
            {
                conditions.Add(Condition(TaskFilterField.Date, TaskFilterOperator.Before,
                    today.ToString("yyyy-MM-dd")));
            }

            if (PriorityHigh.IsChecked == true)
            {
                conditions.Add(Condition(TaskFilterField.Priority, TaskFilterOperator.Is,
                    TaskPriority.High.ToString()));
            }
            else if (PriorityMedium.IsChecked == true)
            {
                conditions.Add(Condition(TaskFilterField.Priority, TaskFilterOperator.Is,
                    TaskPriority.Normal.ToString()));
            }
            else if (PriorityLow.IsChecked == true)
            {
                conditions.Add(Condition(TaskFilterField.Priority, TaskFilterOperator.Is,
                    TaskPriority.Low.ToString()));
            }
            else if (PriorityNone.IsChecked == true)
            {
                conditions.Add(Condition(TaskFilterField.Priority, TaskFilterOperator.Is,
                    TaskPriority.None.ToString()));
            }

            var content = (NormalContentBox.Text ?? string.Empty).Trim();
            if (content.Length > 0)
            {
                conditions.Add(Condition(TaskFilterField.Content, TaskFilterOperator.Contains, content));
            }

            var taskType = TypeCombo.SelectedValue as string;
            if (!string.IsNullOrWhiteSpace(taskType) && taskType != "all")
            {
                taskType = taskType == "任务" ? "task" : taskType == "笔记" ? "note" : taskType;
                conditions.Add(Condition(TaskFilterField.Type, TaskFilterOperator.Is, taskType));
            }

            return conditions;
        }

        private ObservableCollection<TaskFilterCondition> BuildAdvancedConditions()
        {
            var conditions = new ObservableCollection<TaskFilterCondition>();
            foreach (var row in _rows)
            {
                var value = (row.Value ?? string.Empty).Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                if (row.Field == TaskFilterField.List)
                {
                    var choice = _lists.FirstOrDefault(x =>
                        string.Equals(x.Name, value, StringComparison.CurrentCultureIgnoreCase));
                    if (choice != null)
                    {
                        value = choice.Id == Guid.Empty ? "inbox" : choice.Id.ToString("D");
                    }
                    else if (string.Equals(value, "收集箱", StringComparison.CurrentCultureIgnoreCase))
                    {
                        value = "inbox";
                    }
                }
                else if (row.Field == TaskFilterField.Priority)
                {
                    value = value switch
                    {
                        "高" => TaskPriority.High.ToString(),
                        "中" => TaskPriority.Normal.ToString(),
                        "低" => TaskPriority.Low.ToString(),
                        "无" => TaskPriority.None.ToString(),
                        _ => value
                    };
                }
                else if (row.Field == TaskFilterField.Type)
                {
                    value = value switch
                    {
                        "任务" => "task",
                        "笔记" => "note",
                        _ => value
                    };
                }
                else if (row.Field == TaskFilterField.Date)
                {
                    value = NormalizeDateValue(value);
                }

                var value2 = row.Field == TaskFilterField.Date
                    ? NormalizeDateValue(row.Value2)
                    : row.Value2;
                conditions.Add(Condition(row.Field, row.Operator, value, value2));
            }

            return conditions;
        }

        private static string NormalizeDateValue(string value)
        {
            var text = (value ?? string.Empty).Trim();
            switch (text)
            {
                case "今天":
                    return DateTime.Today.ToString("yyyy-MM-dd");
                case "明天":
                    return DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
                case "7天后":
                    return DateTime.Today.AddDays(7).ToString("yyyy-MM-dd");
                default:
                    return text;
            }
        }

        private static TaskFilterCondition Condition(
            TaskFilterField field,
            TaskFilterOperator op,
            string value,
            string value2 = "")
        {
            return new TaskFilterCondition
            {
                Field = field,
                Operator = op,
                Value = value,
                Value2 = value2
            };
        }
    }

    public sealed class FilterOption
    {
        public string Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FilterFieldOption
    {
        public TaskFilterField Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FilterOperatorOption
    {
        public TaskFilterOperator Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FilterConditionRow : ObservableObject
    {
        private static readonly IList<FilterFieldOption> Fields = new List<FilterFieldOption>
        {
            new FilterFieldOption { Value = TaskFilterField.List, Label = "清单" },
            new FilterFieldOption { Value = TaskFilterField.Tag, Label = "标签" },
            new FilterFieldOption { Value = TaskFilterField.Date, Label = "日期" },
            new FilterFieldOption { Value = TaskFilterField.Priority, Label = "优先级" },
            new FilterFieldOption { Value = TaskFilterField.Content, Label = "内容包含" },
            new FilterFieldOption { Value = TaskFilterField.Type, Label = "类型" }
        };

        private static readonly IList<FilterOperatorOption> Operators = new List<FilterOperatorOption>
        {
            new FilterOperatorOption { Value = TaskFilterOperator.Is, Label = "是" },
            new FilterOperatorOption { Value = TaskFilterOperator.IsNot, Label = "不是" },
            new FilterOperatorOption { Value = TaskFilterOperator.Contains, Label = "包含" },
            new FilterOperatorOption { Value = TaskFilterOperator.NotContains, Label = "不包含" },
            new FilterOperatorOption { Value = TaskFilterOperator.Has, Label = "有" },
            new FilterOperatorOption { Value = TaskFilterOperator.NotHas, Label = "没有" },
            new FilterOperatorOption { Value = TaskFilterOperator.On, Label = "当天" },
            new FilterOperatorOption { Value = TaskFilterOperator.Before, Label = "早于" },
            new FilterOperatorOption { Value = TaskFilterOperator.After, Label = "晚于" },
            new FilterOperatorOption { Value = TaskFilterOperator.Between, Label = "区间" }
        };

        private readonly List<ListChoice> _lists;
        private readonly List<string> _tags;
        private readonly List<string> _taskTypes;
        private TaskFilterField _field;
        private TaskFilterOperator _operator;
        private string _value = string.Empty;
        private string _value2 = string.Empty;

        public FilterConditionRow(
            TaskFilterField field,
            TaskFilterOperator op,
            string value,
            string value2,
            IEnumerable<ListChoice> lists,
            IEnumerable<string> tags,
            IEnumerable<string> taskTypes)
        {
            _lists = (lists ?? Enumerable.Empty<ListChoice>()).ToList();
            _tags = (tags ?? Enumerable.Empty<string>()).ToList();
            _taskTypes = (taskTypes ?? Enumerable.Empty<string>()).ToList();
            _field = field;
            _operator = op;
            RefreshValueOptions();
            _value = DisplayValue(field, value);
            _value2 = field == TaskFilterField.Date ? DisplayDate(value2) : (value2 ?? string.Empty);
            RefreshValueOptions();
            if (!string.IsNullOrWhiteSpace(_value2) &&
                !Value2Options.Contains(_value2, StringComparer.CurrentCultureIgnoreCase))
            {
                Value2Options.Add(_value2);
            }
        }

        public IList<FilterFieldOption> FieldOptions => Fields;
        public IList<FilterOperatorOption> OperatorOptions => Operators;
        public ObservableCollection<string> ValueOptions { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> Value2Options { get; } = new ObservableCollection<string>();

        public TaskFilterField Field
        {
            get => _field;
            set
            {
                if (!SetField(ref _field, value))
                {
                    return;
                }

                RefreshValueOptions();
                if (Field != TaskFilterField.Content &&
                    !ValueOptions.Contains(Value, StringComparer.CurrentCultureIgnoreCase))
                {
                    Value = ValueOptions.FirstOrDefault() ?? string.Empty;
                }

                OnPropertyChanged(nameof(UseValueCombo));
                OnPropertyChanged(nameof(ShowValue2));
            }
        }

        public TaskFilterOperator Operator
        {
            get => _operator;
            set
            {
                if (SetField(ref _operator, value))
                {
                    OnPropertyChanged(nameof(ShowValue2));
                }
            }
        }

        public string Value
        {
            get => _value;
            set => SetField(ref _value, value ?? string.Empty);
        }

        public string Value2
        {
            get => _value2;
            set => SetField(ref _value2, value ?? string.Empty);
        }

        public bool UseValueCombo => Field != TaskFilterField.Content;

        public bool ShowValue2 => Field == TaskFilterField.Date && Operator == TaskFilterOperator.Between;

        public string ValueHint => Field == TaskFilterField.Content ? "输入关键词" : "选择值";

        private void RefreshValueOptions()
        {
            ValueOptions.Clear();
            switch (Field)
            {
                case TaskFilterField.List:
                    ValueOptions.Add("收集箱");
                    foreach (var list in _lists.Where(x => x.Id != Guid.Empty))
                    {
                        if (!string.IsNullOrWhiteSpace(list.Name))
                        {
                            ValueOptions.Add(list.Name);
                        }
                    }
                    break;
                case TaskFilterField.Tag:
                    foreach (var tag in _tags)
                    {
                        ValueOptions.Add(tag);
                    }
                    break;
                case TaskFilterField.Date:
                    ValueOptions.Add("今天");
                    ValueOptions.Add("明天");
                    ValueOptions.Add("7天后");
                    break;
                case TaskFilterField.Priority:
                    ValueOptions.Add("高");
                    ValueOptions.Add("中");
                    ValueOptions.Add("低");
                    ValueOptions.Add("无");
                    break;
                case TaskFilterField.Type:
                    ValueOptions.Add("任务");
                    ValueOptions.Add("笔记");
                    break;
            }

            if (!string.IsNullOrWhiteSpace(Value) &&
                !ValueOptions.Contains(Value, StringComparer.CurrentCultureIgnoreCase))
            {
                ValueOptions.Add(Value);
            }

            if (Field == TaskFilterField.Date)
            {
                Value2Options.Clear();
                foreach (var option in ValueOptions)
                {
                    Value2Options.Add(option);
                }
            }
        }

        private string DisplayValue(TaskFilterField field, string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return string.Empty;
            }

            if (field == TaskFilterField.List)
            {
                var list = _lists.FirstOrDefault(x =>
                    x.Id.ToString("D").Equals(text, StringComparison.OrdinalIgnoreCase) ||
                    x.Name.Equals(text, StringComparison.CurrentCultureIgnoreCase) ||
                    (text == "inbox" && x.Id == Guid.Empty));
                return list?.Name ?? (text == "inbox" ? "收集箱" : text);
            }

            if (field == TaskFilterField.Priority)
            {
                return text switch
                {
                    "High" => "高",
                    "Normal" => "中",
                    "Low" => "低",
                    "None" => "无",
                    _ => text
                };
            }

            if (field == TaskFilterField.Type)
            {
                return text switch
                {
                    "task" => "任务",
                    "note" => "笔记",
                    _ => text
                };
            }

            if (field == TaskFilterField.Date)
            {
                return DisplayDate(text);
            }

            return text;
        }

        private static string DisplayDate(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (DateTime.TryParse(text, out var date))
            {
                if (date.Date == DateTime.Today)
                {
                    return "今天";
                }

                if (date.Date == DateTime.Today.AddDays(1))
                {
                    return "明天";
                }

                if (date.Date == DateTime.Today.AddDays(7))
                {
                    return "7天后";
                }
            }

            return text;
        }
    }
}
