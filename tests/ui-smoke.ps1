$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class TaskPupuNativeWindow {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);
    public static List<IntPtr> Windows(uint processId) {
        var result = new List<IntPtr>();
        EnumWindows((hWnd, lParam) => {
            uint owner;
            GetWindowThreadProcessId(hWnd, out owner);
            if (owner == processId && IsWindowVisible(hWnd)) result.Add(hWnd);
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src\TaskPupu\bin\Release\net472\TaskPupu.exe'
$data = Join-Path $root '.tmp\ui-smoke-data'
if (Test-Path $data) { Remove-Item -Recurse -Force $data }
$env:TASKPUPU_DATA_DIR = $data

function Wait-Window([int]$processId, [string]$name, [int]$timeoutSeconds = 20) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    do {
        foreach ($handle in [TaskPupuNativeWindow]::Windows([uint32]$processId)) {
            $candidate = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
            if ($candidate.Current.Name -eq $name -and
                $candidate.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window) {
                return $candidate
            }
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Window '$name' did not appear."
}

function Find-ById($rootElement, [string]$id) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $rootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Find-ByTypeAndName($rootElement, $controlType, [string]$name) {
    $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $typeCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    $condition = New-Object System.Windows.Automation.AndCondition($nameCondition, $typeCondition)
    return $rootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Find-AllByTypeAndName($rootElement, $controlType, [string]$name) {
    $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $typeCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    $condition = New-Object System.Windows.Automation.AndCondition($nameCondition, $typeCondition)
    return $rootElement.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Invoke-Element($element) {
    if ($null -eq $element) { throw 'Element to invoke was not found.' }
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    try {
        $pattern.Invoke()
    }
    catch {
        throw "Invoke failed for '$($element.Current.Name)' (enabled=$($element.Current.IsEnabled)): $($_.Exception.Message)"
    }
}

function Set-Text($element, [string]$value) {
    if ($null -eq $element) { throw 'Text element was not found.' }
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $pattern.SetValue($value)
}

function Read-Data {
    $path = Join-Path $data 'data.json'
    $raw = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
    return $raw | ConvertFrom-Json
}

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw "ASSERT: $message" }
}

function Wait-Until([scriptblock]$condition, [string]$message, [int]$timeoutMs = 9000) {
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    do {
        try {
            if (& $condition) { return }
        }
        catch {
            # The file may be in the middle of an atomic replace.
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "ASSERT: $message"
}

$process = $null
try {
    $process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -PassThru
    $window = Wait-Window $process.Id '任务噗噗'
    Write-Host 'OK window opened'
    try { [TaskPupuNativeWindow]::SetForegroundWindow([IntPtr]$window.Current.NativeWindowHandle) } catch { }
    try { $window.SetFocus() } catch { }
    Start-Sleep -Milliseconds 900
    $window = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$window.Current.NativeWindowHandle)

    $quickAdd = $null
    $quickDeadline = (Get-Date).AddSeconds(15)
    do {
        $quickAdd = Find-ById $window 'QuickAddBox'
        if ($null -ne $quickAdd) { break }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $quickDeadline)
    Assert-True ($null -ne $quickAdd) 'QuickAddBox not found'
    Set-Text $quickAdd 'UIA 测试任务 #UIA !高'
    Start-Sleep -Milliseconds 700
    $addButton = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '添加任务'
    Assert-True ($null -ne $addButton) 'Add button not found'
    Assert-True $addButton.Current.IsEnabled 'Add button is disabled after setting text'
    Invoke-Element $addButton
    Wait-Until { $d = Read-Data; @($d.Tasks | Where-Object { $_.Title -eq 'UIA 测试任务' }).Count -eq 1 } 'Task was not created'

    $dataNow = Read-Data
    $created = @($dataNow.Tasks | Where-Object { $_.Title -eq 'UIA 测试任务' })
    Assert-True ($created[0].Priority -eq 2) 'Priority parsing failed'
    Assert-True (@($created[0].Tags) -contains 'UIA') 'Tag parsing failed'
    Write-Host 'OK quick add and parsing'

    $titleButton = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) 'UIA 测试任务'
    Assert-True ($null -ne $titleButton) 'Task title button not found'
    Invoke-Element $titleButton
    Start-Sleep -Milliseconds 600
    $detailTitle = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Edit) '任务标题'
    Assert-True ($null -ne $detailTitle) 'Detail title was not found'
    Set-Text $detailTitle 'UIA 已编辑任务'
    Wait-Until { $d = Read-Data; @($d.Tasks | Where-Object { $_.Title -eq 'UIA 已编辑任务' }).Count -eq 1 } 'Title edit not saved'
    Write-Host 'OK detail edit'

    $editedTitleButton = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) 'UIA 已编辑任务'
    Assert-True ($null -ne $editedTitleButton) 'Edited task title button not found'
    try { $editedTitleButton.SetFocus() } catch { }
    Start-Sleep -Milliseconds 500
    $checks = Find-AllByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '标记完成或恢复'
    $matchingCheck = $null
    $titleTop = $editedTitleButton.Current.BoundingRectangle.Top
    foreach ($check in $checks) {
        if ($check.Current.IsOffscreen) { continue }
        if ([math]::Abs($check.Current.BoundingRectangle.Top - $titleTop) -le 24) {
            $matchingCheck = $check
            break
        }
    }
    Assert-True ($null -ne $matchingCheck) 'Could not locate checkbox for edited task'
    Invoke-Element $matchingCheck
    Wait-Until { $d = Read-Data; $t = @($d.Tasks | Where-Object { $_.Title -eq 'UIA 已编辑任务' })[0]; $t.IsCompleted -eq $true } 'Completion was not saved'
    $undo = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '撤销'
    Assert-True ($null -ne $undo) 'Undo snackbar missing'
    Wait-Until { $undo.Current.IsEnabled } 'Undo snackbar did not become enabled' 5000
    Invoke-Element $undo
    Wait-Until { $d = Read-Data; $t = @($d.Tasks | Where-Object { $_.Title -eq 'UIA 已编辑任务' })[0]; $t.IsCompleted -eq $false } 'Undo did not restore task'
    Write-Host 'OK completion undo'

    $addList = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '新建清单'
    Invoke-Element $addList
    $listWindow = Wait-Window $process.Id '新建清单'
    $listName = Find-ByTypeAndName $listWindow ([System.Windows.Automation.ControlType]::Edit) '清单名称'
    Set-Text $listName 'UIA 清单'
    $saveButton = Find-ByTypeAndName $listWindow ([System.Windows.Automation.ControlType]::Button) '保存'
    Invoke-Element $saveButton
    Wait-Until { $d = Read-Data; @($d.Lists | Where-Object { $_.Name -eq 'UIA 清单' }).Count -eq 1 } 'List not created'
    Write-Host 'OK list creation'

    $settingsButton = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '设置'
    Invoke-Element $settingsButton
    $settingsWindow = Wait-Window $process.Id '设置 · 任务噗噗'
    Start-Sleep -Milliseconds 500
    $themeCombo = Find-ByTypeAndName $settingsWindow ([System.Windows.Automation.ControlType]::ComboBox) '主题'
    Assert-True ($null -ne $themeCombo) 'Theme combo not found'
    $closeSettings = Find-ByTypeAndName $settingsWindow ([System.Windows.Automation.ControlType]::Button) '关闭设置'
    Invoke-Element $closeSettings
    Start-Sleep -Milliseconds 500
    Write-Host 'OK settings window'

    $todayButton = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '今天'
    Invoke-Element $todayButton
    Start-Sleep -Milliseconds 500
    $searchBox = Find-ById $window 'SearchBox'
    Set-Text $searchBox 'UIA'
    Start-Sleep -Milliseconds 900
    $closeSearch = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Button) '关闭搜索'
    Assert-True ($null -ne $closeSearch) 'Independent search page did not open'
    $emptyTitle = Find-ByTypeAndName $window ([System.Windows.Automation.ControlType]::Text) '没有找到你想要的'
    Assert-True ($null -ne $emptyTitle) 'Search empty state missing'
    Invoke-Element $closeSearch
    Start-Sleep -Milliseconds 500
    Write-Host 'OK independent search page'

    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(8000)) { throw 'App did not exit after close' }
    Write-Host 'OK graceful close'
    Start-Sleep -Seconds 2

    $process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -PassThru
    $window = Wait-Window $process.Id '任务噗噗'
    Wait-Until { $d = Read-Data; @($d.Tasks | Where-Object { $_.Title -eq 'UIA 已编辑任务' }).Count -eq 1 } 'Task data did not persist across restart' 15000
    Write-Host 'OK persistence across restart'
    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(8000)) { throw 'App did not exit after second close' }

    Write-Host 'UI SMOKE PASSED'
}
finally {
    if ($null -ne $process -and -not $process.HasExited) {
        $process.Kill()
    }
}
