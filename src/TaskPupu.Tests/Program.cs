using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;

namespace TaskPupu.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> TempDirectories = new List<string>();

        private static async Task<int> Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("任务噗噗 Core 测试");
            Console.WriteLine("==================");

            await RunAsync("序列化：任务、子任务、标签、附件往返", SerializationRoundTrip);
            await RunAsync("仓储：首次运行、保存、重新加载", RepositoryFirstRunAndReload);
            await RunAsync("仓储：主文件损坏后从备份恢复", RepositoryRecoversFromBackup);
            await RunAsync("归一化：重复 ID、缺失清单、无效日期", NormalizationRepairsData);
            await RunAsync("详情字段：日期、时间、标签、清单联动", DetailFieldBindings);
            await RunAsync("优先级：无、低、中、高四档", PriorityFourLevels);
            await RunAsync("快速添加：日期、时间、优先级、标签、清单", QuickAddFullSyntax);
            await RunAsync("快速添加：默认日期与不误伤 C#", QuickAddDefaultsAndCSharp);
            await RunAsync("快速添加：周期与中文日期", QuickAddWeekdayAndMonthDay);
            await RunAsync("查询：视图、计数、今日进度", QueryViewsCountsAndProgress);
            await RunAsync("查询：新视图、标签、过滤器、垃圾桶", QueryNewViewsAndFilters);
            await RunAsync("筛选：自定义标签过滤器", CustomTagFilters);
            await RunAsync("查询：全局搜索与排序", QuerySearchAndSort);
            await RunAsync("模型：置顶与垃圾桶持久化字段", PinnedAndDeletedRoundTrip);
            await RunAsync("模型：标签预设、自定义过滤器与界面设置", CustomizationRoundTrip);
            await RunAsync("笔记：内部链接与旧提醒配置迁移", NoteLinkAndReminderMigration);
            await RunAsync("日期：时间段、全天与显示文案", DueRangeRoundTrip);
            await RunAsync("模型：默认任务模板、清单置顶与归档", TemplateAndListFlags);
            await RunAsync("日期：农历标签", LunarLabels);
            await RunAsync("附件：复制、重名、链接、缺失、移除引用", AttachmentCopyLinkAndMissing);
            await RunAsync("附件：孤儿扫描与清理", AttachmentOrphanCleanup);
            await RunAsync("附件：重新定位", AttachmentRelocate);
            await RunAsync("备份：导出、检查、恢复文件", BackupRoundTrip);
            await RunAsync("备份：拒绝 zip-slip", BackupRejectsZipSlip);
            await RunAsync("收纳盒：复制、链接、同步、撤销与序列化", FileBoxStorage);
            await RunAsync("收纳盒：MuseScore 乐谱缩略图与元数据", ScorePreviewAndMetadata);
            await RunAsync("AI：任务 JSON 解析与接口地址", AiTaskParsing);
            await RunAsync("AI：API Key 本机加密与回读", AiSettingsKeyRoundTrip);
            await RunAsync("自动整理：Flow 节点执行与序列化", FlowEngineActions);
            await RunAsync("附件与收纳盒：双向复制", AttachmentFileBoxBridge);
            await RunAsync("番茄专注：记录与统计序列化", FocusSessionRoundTrip);
            await RunAsync("子任务：富文本详情序列化", SubtaskDetailsRoundTrip);
            await RunAsync("父子任务：完成级联", ParentCompletionCascades);

            Console.WriteLine();
            Console.WriteLine("通过：" + _passed + "，失败：" + _failed);
            CleanupTempDirectories();
            return _failed == 0 ? 0 : 1;
        }

        private static async Task RunAsync(string name, Func<Task> test)
        {
            try
            {
                await test();
                _passed++;
                Console.WriteLine("  [通过] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [失败] " + name);
                Console.WriteLine("         " + ex.Message);
                if (!(ex is AssertionException))
                {
                    Console.WriteLine(ex.StackTrace);
                }
            }
        }

        private static async Task SerializationRoundTrip()
        {
            var data = SeedDataFactory.Create(new DateTime(2026, 10, 26, 10, 0, 0));
            var task = data.Tasks[0];
            task.NotesHtml = "<p>富文本 <strong>内容</strong></p>";
            task.TaskType = ItemType.Task;
            task.Quadrant = TaskQuadrant.ImportantNotUrgent;
            task.ReminderAt = new DateTime(2026, 10, 27, 18, 0, 0);
            task.ReminderShownAt = new DateTime(2026, 10, 27, 18, 1, 0);
            if (task.Subtasks.Count > 0)
            {
                task.Subtasks[0].DueDate = new DateTime(2026, 10, 27);
                task.Subtasks[0].DueTime = "09:00";
                task.Subtasks[0].DueEndDate = new DateTime(2026, 10, 27);
                task.Subtasks[0].DueEndTime = "10:30";
            }
            task.Attachments.Add(new Attachment
            {
                OriginalName = "说明.txt",
                RelativePath = "说明.txt",
                Mode = AttachmentMode.Copied,
                SizeBytes = 123,
                AddedAt = new DateTime(2026, 10, 26, 8, 0, 0)
            });
            task.Attachments.Add(new Attachment
            {
                OriginalName = "外链.pdf",
                LinkedPath = @"C:\Docs\外链.pdf",
                Mode = AttachmentMode.Linked,
                SizeBytes = 456
            });

            var json = DataSerializer.Serialize(data);
            AssertTrue(json.Length > 100, "序列化输出过短");
            var clone = DataSerializer.Deserialize<AppData>(json);

            AssertEqual(1, clone.Version, "版本");
            AssertEqual(data.Tasks.Count, clone.Tasks.Count, "任务数量");
            AssertEqual(data.Lists.Count, clone.Lists.Count, "清单数量");
            AssertEqual(2, clone.Tasks[0].Attachments.Count, "附件数量");
            AssertEqual("说明.txt", clone.Tasks[0].Attachments[0].OriginalName, "附件名称");
            AssertEqual(AttachmentMode.Linked, clone.Tasks[0].Attachments[1].Mode, "附件模式");
            AssertTrue(clone.Tasks[0].Subtasks.Count > 0, "子任务未序列化");
            AssertTrue(clone.Tasks[0].Tags.Count > 0, "标签未序列化");
            AssertEqual("<p>富文本 <strong>内容</strong></p>", clone.Tasks[0].NotesHtml, "富文本未序列化");
            AssertEqual(ItemType.Task, clone.Tasks[0].TaskType, "类型未序列化");
            AssertEqual(TaskQuadrant.ImportantNotUrgent, clone.Tasks[0].Quadrant, "四象限未序列化");
            AssertTrue(clone.Tasks[0].ReminderAt.HasValue, "提醒时间未序列化");
            AssertTrue(clone.Tasks[0].ReminderShownAt.HasValue, "提醒已显示时间未序列化");
            if (clone.Tasks[0].Subtasks.Count > 0)
            {
                AssertEqual("09:00", clone.Tasks[0].Subtasks[0].DueTime, "子任务时间未序列化");
                AssertEqual("10:30", clone.Tasks[0].Subtasks[0].DueEndTime, "子任务结束时间未序列化");
            }
        }

        private static Task RepositoryFirstRunAndReload()
        {
            var root = NewTempDir("repo");
            var paths = new AppPaths(root);
            var repo = new TaskRepository(paths);
            var load = repo.Load();
            AssertTrue(load.FirstRun, "首次运行标记");
            AssertTrue(File.Exists(paths.DataFile), "数据文件未创建");
            AssertEqual(6, load.Data.Tasks.Count, "示例任务数");

            load.Data.Tasks[0].Title = "修改后的标题";
            repo.Save(load.Data);

            var reload = new TaskRepository(paths).Load();
            AssertFalse(reload.FirstRun, "不应再次首次运行");
            AssertEqual("修改后的标题", reload.Data.Tasks[0].Title, "重新加载标题");
            AssertTrue(Directory.GetFiles(paths.BackupsRoot, "auto-*.json").Length > 0, "缺少自动备份");
            return Task.CompletedTask;
        }

        private static Task RepositoryRecoversFromBackup()
        {
            var root = NewTempDir("recover");
            var paths = new AppPaths(root);
            var repo = new TaskRepository(paths);
            var data = repo.Load().Data;

            data.Tasks[0].Title = "备份中的标题";
            repo.Save(data);
            repo.Save(data);
            AssertTrue(File.Exists(paths.BackupFile), "缺少 .bak");

            File.WriteAllText(paths.DataFile, "{ not valid json", Encoding.UTF8);
            var recovered = new TaskRepository(paths).Load();
            AssertTrue(recovered.Recovered, "未标记恢复");
            AssertTrue(recovered.Warning != null, "缺少恢复提示");
            AssertTrue(recovered.Data.Tasks.Count > 0, "恢复后没有任务");
            AssertTrue(recovered.CorruptBackupPath == null || File.Exists(recovered.CorruptBackupPath), "损坏文件未保留");
            return Task.CompletedTask;
        }

        private static Task NormalizationRepairsData()
        {
            var data = new AppData
            {
                Lists = new System.Collections.ObjectModel.ObservableCollection<TaskList>(),
                Tasks = new System.Collections.ObjectModel.ObservableCollection<TaskItem>()
            };
            var sharedId = Guid.NewGuid();
            var first = new TaskItem { Id = sharedId, Title = "  任务一  ", ListId = Guid.NewGuid() };
            var second = new TaskItem { Id = sharedId, Title = "" };
            first.Tags.Add("重复");
            first.Tags.Add("重复");
            data.Tasks.Add(first);
            data.Tasks.Add(second);

            TaskRepository.Normalize(data);
            AssertTrue(first.Id != second.Id, "重复 ID 未修复");
            AssertEqual("任务一", first.Title, "标题未裁剪");
            AssertNull(first.ListId, "缺失清单未清空");
            AssertEqual("未命名任务", second.Title, "空标题未修复");
            AssertEqual(1, first.Tags.Count, "重复标签未去重");
            AssertTrue(data.Settings != null, "设置未初始化");
            return Task.CompletedTask;
        }

        private static Task DetailFieldBindings()
        {
            var task = new TaskItem { Title = "详情" };
            task.DueDateText = "2026-11-05";
            AssertEqual(new DateTime(2026, 11, 5), task.DueDate.Value, "DueDateText 解析");

            task.DueTime = "9:30";
            AssertEqual("09:30", task.DueTime, "时间归一化");
            task.DueTime = "25:99";
            AssertEqual(string.Empty, task.DueTime, "无效时间应清空");
            task.DueTime = "18:00";
            task.DueDateText = string.Empty;
            AssertTrue(task.DueDate == null, "清空日期失败");
            AssertEqual(string.Empty, task.DueTime, "清空日期时应同时清空时间");

            task.TagsText = "工作，重点 工作 #阅读";
            AssertEqual(3, task.Tags.Count, "标签输入解析数量");
            AssertTrue(task.Tags.Contains("工作"), "标签缺失");
            AssertTrue(task.Tags.Contains("阅读"), "井号标签缺失");

            var listId = Guid.NewGuid();
            task.ListIdPicker = listId;
            AssertEqual(listId, task.ListId.Value, "清单选择");
            task.ListIdPicker = Guid.Empty;
            AssertTrue(task.ListId == null, "收集箱选择未清空清单");
            return Task.CompletedTask;
        }

        private static Task PriorityFourLevels()
        {
            var task = new TaskItem { Title = "默认" };
            AssertEqual(TaskPriority.None, task.Priority, "默认优先级应为无");
            AssertEqual("无", task.PriorityLabel, "无优先级文案");

            task.Priority = TaskPriority.Low;
            AssertEqual("低", task.PriorityLabel, "低优先级文案");
            task.Priority = TaskPriority.Normal;
            AssertEqual("中", task.PriorityLabel, "中优先级文案");
            task.Priority = TaskPriority.High;
            AssertEqual("高", task.PriorityLabel, "高优先级文案");

            var medium = QuickAddParser.Parse("!中 整理", new TaskList[0], DateTime.Now);
            AssertEqual(TaskPriority.Normal, medium.Priority, "!中 应映射到中优先级");
            var none = QuickAddParser.Parse("!无 整理", new TaskList[0], DateTime.Now);
            AssertEqual(TaskPriority.None, none.Priority, "!无 应映射到无优先级");

            var tasks = new List<TaskItem>
            {
                new TaskItem { Title = "无", Priority = TaskPriority.None },
                new TaskItem { Title = "低", Priority = TaskPriority.Low },
                new TaskItem { Title = "高", Priority = TaskPriority.High },
                new TaskItem { Title = "中", Priority = TaskPriority.Normal }
            };
            var sorted = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.All,
                Status = StatusFilter.Open,
                Sort = SortMode.Priority
            }, DateTime.Now);
            AssertEqual("高", sorted.Open[0].Title, "优先级排序第一名");
            AssertEqual("中", sorted.Open[1].Title, "优先级排序第二名");
            AssertEqual("低", sorted.Open[2].Title, "优先级排序第三名");
            AssertEqual("无", sorted.Open[3].Title, "优先级排序最后一名");
            return Task.CompletedTask;
        }

        private static Task QuickAddFullSyntax()
        {
            var list = new TaskList { Name = "工作" };
            var now = new DateTime(2026, 10, 26, 10, 0, 0);
            var draft = QuickAddParser.Parse("明天 09:30 写周报 #工作 #重点 !高 @工作", new[] { list }, now);

            AssertEqual("写周报", draft.Title, "标题");
            AssertEqual(new DateTime(2026, 10, 27), draft.DueDate.Value, "日期");
            AssertEqual("09:30", draft.DueTime, "时间");
            AssertEqual(TaskPriority.High, draft.Priority, "优先级");
            AssertEqual(2, draft.Tags.Count, "标签数量");
            AssertEqual(list.Id, draft.ListId.Value, "清单");
            return Task.CompletedTask;
        }

        private static Task QuickAddDefaultsAndCSharp()
        {
            var lists = new[] { new TaskList { Name = "工作" } };
            var now = new DateTime(2026, 10, 26, 10, 0, 0);
            var csharp = QuickAddParser.Parse("C# 学习", lists, now);
            AssertEqual("C# 学习", csharp.Title, "C# 标题被破坏");
            AssertEqual(0, csharp.Tags.Count, "C# 被误判为标签");

            var withDefault = QuickAddParser.Parse("19:00 开会", lists, now, now);
            AssertEqual(new DateTime(2026, 10, 26), withDefault.DueDate.Value, "默认日期");
            AssertEqual("19:00", withDefault.DueTime, "默认时间");
            AssertEqual("开会", withDefault.Title, "默认时间标题");

            var noDate = QuickAddParser.Parse("19:00 开会", lists, now);
            AssertTrue(noDate.DueDate == null, "无日期时不应凭空补日期");
            AssertEqual("19:00 开会", noDate.Title, "无日期时时间应保留");
            return Task.CompletedTask;
        }

        private static Task QuickAddWeekdayAndMonthDay()
        {
            var lists = new[] { new TaskList { Name = "工作" } };
            var monday = new DateTime(2026, 10, 26, 10, 0, 0);
            var nextMonday = QuickAddParser.Parse("下周一 复盘", lists, monday);
            AssertEqual(new DateTime(2026, 11, 2), nextMonday.DueDate.Value, "下周一");

            var thisMonday = QuickAddParser.Parse("周一 复盘", lists, monday);
            AssertEqual(monday.Date, thisMonday.DueDate.Value, "本周一");

            var monthDay = QuickAddParser.Parse("10月30日 交方案", lists, monday);
            AssertEqual(new DateTime(2026, 10, 30), monthDay.DueDate.Value, "中文日期");

            var iso = QuickAddParser.Parse("2026-12-01 归档", lists, monday);
            AssertEqual(new DateTime(2026, 12, 1), iso.DueDate.Value, "ISO 日期");
            return Task.CompletedTask;
        }

        private static Task QueryViewsCountsAndProgress()
        {
            var now = new DateTime(2026, 10, 26, 10, 0, 0);
            var list = new TaskList { Name = "工作" };
            var tasks = new List<TaskItem>
            {
                MakeTask("逾期", now.Date.AddDays(-1), false),
                MakeTask("今天", now.Date, false),
                MakeTask("明天", now.Date.AddDays(1), false),
                MakeTask("本周", now.Date.AddDays(4), false),
                MakeTask("以后", now.Date.AddDays(20), false),
                MakeTask("无日期", null, false),
                MakeTask("今天完成", now.Date.AddDays(-3), true, now.Date.AddHours(9)),
                MakeTask("昨天完成", now.Date.AddDays(-4), true, now.Date.AddDays(-1))
            };
            tasks[1].ListId = list.Id;
            tasks[2].ListId = list.Id;

            var today = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Today,
                Status = StatusFilter.Open
            }, now);
            AssertEqual(2, today.Open.Count, "今天待办数量");
            AssertEqual(0, today.Completed.Count, "今天待办不应包含完成");

            var todayAll = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Today,
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, todayAll.Completed.Count, "今天应包含今天完成");

            var upcoming = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Upcoming,
                Status = StatusFilter.Open
            }, now);
            AssertEqual(2, upcoming.Open.Count, "即将到期数量");

            var counts = TaskQuery.GetCounts(tasks, new[] { list }, now);
            AssertEqual(2, counts.Today, "计数 Today");
            AssertEqual(2, counts.Upcoming, "计数 Upcoming");
            AssertEqual(2, counts.Lists[list.Id], "工作清单计数");
            AssertEqual(2, counts.Completed, "完成计数");

            var progress = TaskQuery.GetTodayProgress(tasks, now);
            AssertEqual(1, progress.Done, "进度已完成");
            AssertEqual(3, progress.Total, "进度总数");
            AssertEqual(33, progress.Percent, "进度百分比");
            return Task.CompletedTask;
        }

        private static Task QueryNewViewsAndFilters()
        {
            var now = new DateTime(2026, 10, 26, 10, 0, 0);
            var tomorrowTask = MakeTask("明天高优先级", now.Date.AddDays(1), false);
            tomorrowTask.Priority = TaskPriority.High;
            tomorrowTask.Tags.Add("UIA");
            tomorrowTask.Attachments.Add(new Attachment
            {
                OriginalName = "文件.txt",
                Mode = AttachmentMode.Linked,
                LinkedPath = @"C:\temp\文件.txt"
            });

            var laterTask = MakeTask("两天后学习", now.Date.AddDays(2), false);
            laterTask.Tags.Add("学习");

            var pinnedTask = MakeTask("置顶任务", now.Date, false);
            pinnedTask.IsPinned = true;

            var deletedTask = MakeTask("已删除", null, false);
            deletedTask.DeletedAt = now;
            deletedTask.Tags.Add("UIA");

            var completedTask = MakeTask("已完成", null, true, now.AddHours(-1));

            var tasks = new List<TaskItem> { tomorrowTask, laterTask, pinnedTask, deletedTask, completedTask };

            var all = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.All,
                Status = StatusFilter.All
            }, now);
            AssertEqual(3, all.Open.Count, "所有视图应排除垃圾桶");
            AssertEqual(1, all.Completed.Count, "所有视图已完成数量");
            AssertEqual("置顶任务", all.Open[0].Title, "置顶任务应排在最前");

            var tomorrow = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Tomorrow,
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, tomorrow.Open.Count, "明天视图数量");
            AssertEqual("明天高优先级", tomorrow.Open[0].Title, "明天视图内容");

            var tag = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Tag,
                Tag = "UIA",
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, tag.Open.Count, "标签视图应排除垃圾桶");
            AssertEqual("明天高优先级", tag.Open[0].Title, "标签视图内容");

            var filterWithFiles = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Filter = TaskFilterKind.WithAttachments,
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, filterWithFiles.Open.Count, "有附件过滤器数量");

            var filterHigh = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Filter = TaskFilterKind.HighPriority,
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, filterHigh.Open.Count, "高优先级过滤器数量");

            var trash = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Trash,
                Status = StatusFilter.All
            }, now);
            AssertEqual(1, trash.Open.Count, "垃圾桶数量");

            var counts = TaskQuery.GetCounts(tasks, new TaskList[0], now);
            AssertEqual(1, counts.Tomorrow, "明天计数");
            AssertEqual(1, counts.Trash, "垃圾桶计数");
            AssertEqual(1, counts.Tags["UIA"], "标签计数应排除垃圾桶");
            AssertEqual(1, counts.Filters[TaskFilterKind.WithAttachments], "附件过滤器计数");
            AssertEqual(1, counts.Filters[TaskFilterKind.HighPriority], "高优先级过滤器计数");
            return Task.CompletedTask;
        }

        private static Task CustomizationRoundTrip()
        {
            var data = SeedDataFactory.Create(new DateTime(2026, 10, 26, 10, 0, 0));
            data.TagPresets.Add(new TagPreset { Name = "常用" });
            data.TagPresets.Add(new TagPreset { Name = "重点" });
            var filter = new TaskFilterDefinition
            {
                Name = "重点阅读",
                MatchAll = true
            };
            filter.Tags.Add("重点");
            filter.Tags.Add("阅读");
            filter.SearchText = "周报";
            filter.Conditions.Add(new TaskFilterCondition
            {
                Field = TaskFilterField.Priority,
                Operator = TaskFilterOperator.Is,
                Value = "High"
            });
            data.TaskFilters.Add(filter);
            data.Settings.TaskTypes.Add("项目");
            data.Settings.NoteTemplates.Add(new NoteTemplate
            {
                Name = "项目笔记",
                Title = "项目笔记",
                TagsText = "项目",
                Content = "项目概述",
                Priority = TaskPriority.High,
                IsPinned = true
            });
            data.Settings.TagOrder.Add("项目");
            data.Settings.FilterOrder.Add("high");
            data.Settings.RemindersEnabled = false;
            data.Settings.ReminderProfiles.Add(new TaskReminderProfile
            {
                Name = "工作提醒",
                SoundPath = @"reminders\sound-work.wav",
                BackgroundPath = @"reminders\background-work.png",
                PopupText = "处理一下这件事"
            });
            data.Settings.ShowRail = false;
            data.Settings.RailOnRight = true;
            if (data.Settings.RailItemSettings.Count > 0)
            {
                data.Settings.RailItemSettings[0].IconPath = @"icons\rail-all.png";
            }
            data.Settings.BackgroundImagePath = @"background\custom.png";
            data.Settings.AvatarImagePath = @"avatar\custom.png";
            data.Settings.QuickTimeRanges.Add("08:30-09:30");
            data.Settings.ShowLists = false;
            data.Settings.ShowTags = false;
            data.Settings.ShowFilters = false;
            data.Settings.ShowQuickAddModule = false;
            data.Settings.ShowCompletedGroup = false;
            data.Settings.ShowDetailNotes = false;
            data.Settings.ShowDetailSubtasks = false;
            data.Settings.ShowDetailAttachments = false;

            var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
            AssertEqual(2, clone.TagPresets.Count, "标签预设未序列化");
            AssertEqual("常用", clone.TagPresets[0].Name, "标签预设内容");
            AssertEqual(1, clone.TaskFilters.Count, "自定义过滤器未序列化");
            AssertEqual("重点阅读", clone.TaskFilters[0].Name, "过滤器名称");
            AssertEqual(2, clone.TaskFilters[0].Tags.Count, "过滤器标签");
            AssertTrue(clone.TaskFilters[0].MatchAll, "过滤器匹配方式");
            AssertEqual("周报", clone.TaskFilters[0].SearchText, "过滤器关键词");
            AssertEqual(1, clone.TaskFilters[0].Conditions.Count, "过滤器条件");
            AssertEqual("High", clone.TaskFilters[0].Conditions[0].Value, "过滤器条件值");
            AssertTrue(!clone.Settings.ShowRail, "图标栏显隐未序列化");
            AssertTrue(clone.Settings.RailOnRight, "图标栏位置未序列化");
            AssertEqual(@"icons\rail-all.png", clone.Settings.RailItemSettings[0].IconPath, "图标图片未序列化");
            AssertTrue(!clone.Settings.TaskTypes.Any(), "固定类型不应保留自定义类型");
            AssertTrue(clone.Settings.NoteTemplates.Any(x => x.Name == "项目笔记"), "笔记模板未序列化");
            AssertTrue(clone.Settings.NoteTemplates.Any(x => x.Name == "项目笔记" && x.IsPinned), "笔记模板置顶未序列化");
            AssertTrue(clone.Settings.TagOrder.Contains("项目"), "标签顺序未序列化");
            AssertTrue(clone.Settings.FilterOrder.Contains("high"), "过滤器顺序未序列化");
            AssertFalse(clone.Settings.RemindersEnabled, "提醒开关未序列化");
            AssertEqual(1, clone.Settings.ReminderProfiles.Count, "提醒配置数量");
            AssertEqual("工作提醒", clone.Settings.ReminderProfiles[0].Name, "提醒名称未序列化");
            AssertEqual("处理一下这件事", clone.Settings.ReminderProfiles[0].PopupText, "提醒文字未序列化");
            AssertEqual(@"background\custom.png", clone.Settings.BackgroundImagePath, "背景路径");
            AssertEqual(@"avatar\custom.png", clone.Settings.AvatarImagePath, "头像路径");
            AssertTrue(clone.Settings.QuickTimeRanges.Contains("08:30-09:30"), "快速时间未序列化");
            AssertTrue(!clone.Settings.ShowLists, "模块开关未序列化");
            AssertTrue(!clone.Settings.ShowDetailAttachments, "详情模块开关未序列化");
            return Task.CompletedTask;
        }

        private static Task NoteLinkAndReminderMigration()
        {
            var noteId = Guid.NewGuid();
            var link = NoteLinkHelper.Create(noteId);
            AssertTrue(NoteLinkHelper.TryParse(link, out var parsed), "笔记链接无法解析");
            AssertEqual(noteId, parsed, "笔记链接 ID 不一致");
            AssertFalse(NoteLinkHelper.TryParse("https://example.com", out _), "普通网址不应识别为笔记链接");

            var taskId = Guid.NewGuid();
            var taskLink = InternalLinkHelper.CreateTask(taskId);
            AssertTrue(InternalLinkHelper.TryParse(taskLink, out var taskKind, out var parsedTaskId), "任务链接无法解析");
            AssertEqual(InternalLinkKind.Task, taskKind, "任务链接类型错误");
            AssertEqual(taskId, parsedTaskId, "任务链接 ID 不一致");

            var note = new NoteItem { Title = "动态测试" };
            note.AddActivity("煜煜", "修改标题", "新标题：动态测试");
            var noteClone = DataSerializer.Deserialize<NoteItem>(DataSerializer.Serialize(note));
            AssertEqual(1, noteClone.Activities.Count, "笔记动态未序列化");
            AssertEqual("煜煜", noteClone.Activities[0].UserName, "笔记动态用户未序列化");
            AssertEqual("修改标题", noteClone.Activities[0].Action, "笔记动态动作未序列化");

            var legacyJson = "{\"TaskType\":\"工作\",\"SoundPath\":\"reminders\\\\sound-old.wav\"," +
                             "\"BackgroundPath\":\"reminders\\\\background-old.png\",\"PopupText\":\"旧提醒\"}";
            var profile = DataSerializer.Deserialize<TaskReminderProfile>(legacyJson);
            AssertEqual("工作", profile.Name, "旧提醒名称未迁移");
            AssertEqual(@"reminders\sound-old.wav", profile.SoundPath, "旧提醒声音未保留");
            AssertTrue(profile.Id != Guid.Empty, "旧提醒缺少 ID");

            var template = new NoteTemplate
            {
                Name = "带格式",
                Content = "纯文本",
                ContentHtml = "<p>富文本</p>",
                Priority = TaskPriority.High,
                IsPinned = true
            };
            var clone = DataSerializer.Deserialize<NoteTemplate>(DataSerializer.Serialize(template));
            AssertEqual("<p>富文本</p>", clone.ContentHtml, "笔记模板富文本未序列化");
            AssertEqual(TaskPriority.High, clone.Priority, "笔记模板优先级未序列化");
            AssertTrue(clone.IsPinned, "笔记模板置顶未序列化");
            return Task.CompletedTask;
        }

        private static Task DueRangeRoundTrip()        {
            var task = new TaskItem
            {
                Title = "时间段任务",
                DueDate = new DateTime(2026, 10, 26),
                DueTime = "20:00",
                DueEndDate = new DateTime(2026, 10, 26),
                DueEndTime = "21:30"
            };
            AssertTrue(task.HasDueRange, "时间段应识别为范围");
            AssertTrue(task.DetailDueLabel.Contains("20:00"), "时间段开始时间");
            AssertTrue(task.DetailDueLabel.Contains("21:30"), "时间段结束时间");

            var clone = DataSerializer.Deserialize<TaskItem>(DataSerializer.Serialize(task));
            AssertEqual(new DateTime(2026, 10, 26), clone.DueEndDate.Value, "结束日期未序列化");
            AssertEqual("21:30", clone.DueEndTime, "结束时间未序列化");
            AssertTrue(clone.HasDueRange, "序列化后时间段丢失");

            var allDay = new TaskItem
            {
                Title = "全天任务",
                DueDate = new DateTime(2026, 10, 26),
                DueEndDate = new DateTime(2026, 10, 27),
                DueAllDay = true
            };
            AssertTrue(allDay.HasDueRange, "全天范围");
            AssertTrue(allDay.DetailDueLabel.Contains("全天"), "全天文案");

            var single = new TaskItem
            {
                Title = "单日任务",
                DueDate = new DateTime(2026, 10, 26),
                DueTime = "18:00"
            };
            AssertTrue(!single.HasDueRange, "单日不应识别为范围");
            return Task.CompletedTask;
        }

        private static Task TemplateAndListFlags()
        {
            var data = SeedDataFactory.Create(new DateTime(2026, 10, 26, 10, 0, 0));
            data.Lists[0].IsPinned = true;
            data.Lists[1].IsArchived = true;
            data.Settings.TaskTemplate.Enabled = true;
            data.Settings.TaskTemplate.ListId = data.Lists[0].Id;
            data.Settings.TaskTemplate.Priority = TaskPriority.High;
            data.Settings.TaskTemplate.DueOffsetDays = 1;
            data.Settings.TaskTemplate.DueTime = "09:00";
            data.Settings.TaskTemplate.TagsText = "模板 测试";
            data.Settings.TaskTemplate.Notes = "模板内容";
            data.Settings.TaskTemplate.NotesHtml = "<p>模板<strong>内容</strong></p>";
            data.Settings.TaskTemplate.TaskType = "工作";
            data.Settings.TaskTemplate.DueEndOffsetDays = 2;
            data.Settings.TaskTemplate.DueEndTime = "10:00";
            data.Settings.TaskTemplate.DueAllDay = true;
            data.Settings.TaskTemplate.SubtasksText = "第一步\n第二步";

            var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
            AssertTrue(clone.Lists[0].IsPinned, "清单置顶未序列化");
            AssertTrue(clone.Lists[1].IsArchived, "清单归档未序列化");
            AssertTrue(clone.Settings.TaskTemplate.Enabled, "模板启用未序列化");
            AssertEqual(data.Lists[0].Id, clone.Settings.TaskTemplate.ListId.Value, "模板清单");
            AssertEqual(TaskPriority.High, clone.Settings.TaskTemplate.Priority, "模板优先级");
            AssertEqual(1, clone.Settings.TaskTemplate.DueOffsetDays.Value, "模板日期偏移");
            AssertEqual("09:00", clone.Settings.TaskTemplate.DueTime, "模板时间");
            AssertEqual("工作", clone.Settings.TaskTemplate.TaskType, "模板任务类型");
            AssertEqual("<p>模板<strong>内容</strong></p>", clone.Settings.TaskTemplate.NotesHtml, "模板富文本");
            AssertEqual(2, clone.Settings.TaskTemplate.DueEndOffsetDays.Value, "模板结束日期");
            AssertTrue(clone.Settings.TaskTemplate.DueAllDay, "模板全天");
            AssertEqual("模板 测试", clone.Settings.TaskTemplate.TagsText, "模板标签");
            AssertEqual("第一步\n第二步", clone.Settings.TaskTemplate.SubtasksText, "模板子任务");
            return Task.CompletedTask;
        }

        private static Task LunarLabels()
        {
            var springFestival = new DateTime(2026, 2, 17);
            var label = LunarDateHelper.GetLabel(springFestival);
            AssertTrue(!string.IsNullOrWhiteSpace(label), "农历标签为空");
            AssertTrue(LunarDateHelper.GetLabel(DateTime.Today).Length > 0, "今天农历标签为空");
            return Task.CompletedTask;
        }

        private static Task PinnedAndDeletedRoundTrip()
        {
            var data = SeedDataFactory.Create(new DateTime(2026, 10, 26, 10, 0, 0));
            data.Tasks[0].IsPinned = true;
            data.Tasks[1].DeletedAt = new DateTime(2026, 10, 26, 9, 0, 0);
            data.Tasks[2].DueDate = DateTime.Today.AddDays(-1);
            AssertTrue(data.Tasks[2].DetailDueLabel.Contains("延期1天"), "详情延期文案错误");

            var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
            AssertTrue(clone.Tasks[0].IsPinned, "置顶字段未序列化");
            AssertTrue(clone.Tasks[1].IsDeleted, "垃圾桶字段未序列化");
            AssertTrue(clone.Tasks[2].DetailDueLabel.Contains("延期1天"), "详情日期文案未保持");
            return Task.CompletedTask;
        }

        private static Task CustomTagFilters()
        {
            var onlyA = new TaskItem { Title = "只有A" };
            onlyA.Tags.Add("A");
            var onlyB = new TaskItem { Title = "只有B" };
            onlyB.Tags.Add("B");
            var both = new TaskItem { Title = "A和B" };
            both.Tags.Add("A");
            both.Tags.Add("B");
            var none = new TaskItem { Title = "没有标签" };
            var tasks = new List<TaskItem> { onlyA, onlyB, both, none };

            AssertTrue(TaskQuery.MatchesFilterTags(onlyA, new[] { "A" }, false), "单标签匹配失败");
            AssertTrue(TaskQuery.MatchesFilterTags(both, new[] { "A", "B" }, true), "全部匹配失败");
            AssertTrue(!TaskQuery.MatchesFilterTags(onlyA, new[] { "A", "B" }, true), "全部匹配不应命中");
            AssertTrue(TaskQuery.MatchesFilterTags(onlyA, new[] { "A", "B" }, false), "任意匹配失败");
            AssertTrue(!TaskQuery.MatchesFilterTags(none, new[] { "A" }, false), "空标签不应命中");

            var any = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Status = StatusFilter.Open,
                FilterTags = new[] { "A", "B" },
                FilterMatchAll = false
            }, DateTime.Now);
            AssertEqual(3, any.Open.Count, "任意标签过滤数量");

            var all = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Status = StatusFilter.Open,
                FilterTags = new[] { "A", "B" },
                FilterMatchAll = true
            }, DateTime.Now);
            AssertEqual(1, all.Open.Count, "全部标签过滤数量");
            AssertEqual("A和B", all.Open[0].Title, "全部标签过滤内容");

            var keyword = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Status = StatusFilter.Open,
                FilterTags = new string[0],
                FilterSearch = "A和B"
            }, DateTime.Now);
            AssertEqual(1, keyword.Open.Count, "关键词过滤器数量");
            AssertEqual("A和B", keyword.Open[0].Title, "关键词过滤器内容");

            var condition = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Status = StatusFilter.Open,
                FilterConditions = new[]
                {
                    new TaskFilterCondition
                    {
                        Field = TaskFilterField.Tag,
                        Operator = TaskFilterOperator.Has,
                        Value = "A"
                    }
                },
                FilterMatchAll = true
            }, DateTime.Now);
            AssertEqual(2, condition.Open.Count, "条件过滤器数量");

            var conditionMissing = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Filter,
                Status = StatusFilter.Open,
                FilterConditions = new[]
                {
                    new TaskFilterCondition
                    {
                        Field = TaskFilterField.Content,
                        Operator = TaskFilterOperator.Contains,
                        Value = "不会出现的词"
                    }
                },
                FilterMatchAll = true
            }, DateTime.Now);
            AssertEqual(0, conditionMissing.Open.Count, "条件过滤器空结果");
            return Task.CompletedTask;
        }

        private static Task QuerySearchAndSort()
        {
            var now = new DateTime(2026, 10, 26, 10, 0, 0);
            var a = MakeTask("无日期任务", null, false);
            a.Notes = "这里包含关键字：蓝鲸";
            var b = MakeTask("明天任务", now.Date.AddDays(1), false);
            b.Priority = TaskPriority.High;
            var c = MakeTask("今天任务", now.Date, false);
            c.Priority = TaskPriority.Low;
            c.Attachments.Add(new Attachment { OriginalName = "蓝鲸报告.pdf", Mode = AttachmentMode.Linked, LinkedPath = "x" });
            var d = MakeTask("完成", null, true, now.AddHours(-1));
            var tasks = new List<TaskItem> { a, b, c, d };

            var search = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.Upcoming,
                Status = StatusFilter.Open,
                Search = "蓝鲸"
            }, now);
            AssertEqual(2, search.Open.Count, "全局搜索应忽略视图/状态");
            AssertEqual(0, search.Completed.Count, "搜索完成分组");

            var byDue = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.All,
                Status = StatusFilter.Open,
                Sort = SortMode.DueDate
            }, now);
            AssertEqual("今天任务", byDue.Open[0].Title, "按截止时间排序");
            AssertEqual("无日期任务", byDue.Open[byDue.Open.Count - 1].Title, "无日期置后");

            var byPriority = TaskQuery.FilterAndSort(tasks, new TaskQueryOptions
            {
                View = TaskViewKind.All,
                Status = StatusFilter.Open,
                Sort = SortMode.Priority
            }, now);
            AssertEqual("明天任务", byPriority.Open[0].Title, "按优先级排序");
            return Task.CompletedTask;
        }

        private static async Task AttachmentCopyLinkAndMissing()
        {
            var paths = new AppPaths(NewTempDir("attach"));
            var service = new AttachmentService(paths, null, file => File.Delete(file));
            var task = new TaskItem { Title = "带附件的任务" };
            var sourceDir = NewTempDir("sources");
            var firstSource = Path.Combine(sourceDir, "资料.txt");
            var secondSource = Path.Combine(sourceDir, "说明.txt");
            File.WriteAllText(firstSource, "hello", Encoding.UTF8);
            File.WriteAllText(secondSource, "world", Encoding.UTF8);
            var linkedSource = Path.Combine(sourceDir, "外链.txt");
            File.WriteAllText(linkedSource, "link", Encoding.UTF8);

            var added = await service.AddFilesAsync(task, new[] { firstSource, secondSource }, AttachmentMode.Copied);
            AssertEqual(2, added.Added.Count, "复制附件数量");
            AssertEqual(2, task.Attachments.Count, "任务附件数量");
            AssertTrue(File.Exists(service.GetFullPath(task, task.Attachments[0])), "复制文件不存在");

            var duplicate = await service.AddFilesAsync(task, new[] { firstSource }, AttachmentMode.Copied);
            AssertEqual(1, duplicate.Added.Count, "重复复制应生成新文件");
            AssertTrue(File.Exists(service.GetFullPath(task, duplicate.Added[0])), "重名复制文件不存在");
            AssertTrue(Path.GetFileName(duplicate.Added[0].RelativePath).Contains("(2)"), "重名未加序号");

            var linked = await service.AddFilesAsync(task, new[] { linkedSource }, AttachmentMode.Linked);
            AssertEqual(1, linked.Added.Count, "链接附件数量");
            AssertEqual(AttachmentMode.Linked, linked.Added[0].Mode, "链接模式");
            AssertEqual(linkedSource, linked.Added[0].LinkedPath, "链接路径");
            AssertTrue(linked.Added[0].SourceModifiedAt.HasValue, "链接文件未记录修改时间");

            File.AppendAllText(linkedSource, " updated", Encoding.UTF8);
            File.SetLastWriteTimeUtc(linkedSource, DateTime.UtcNow.AddMinutes(2));
            service.UpdateAttachmentStatus(task, linked.Added[0]);
            AssertTrue(linked.Added[0].IsChanged, "链接文件变化未检测");
            File.Delete(linkedSource);
            service.UpdateAttachmentStatus(task, linked.Added[0]);
            AssertTrue(linked.Added[0].IsMissing, "链接文件缺失未检测");

            var copied = task.Attachments.First(x => x.Mode == AttachmentMode.Copied);
            var copiedPath = service.GetFullPath(task, copied);
            File.Delete(copiedPath);
            service.UpdateAttachmentStatus(task, copied);
            AssertTrue(copied.IsMissing, "缺失状态未更新");

            service.RemoveReference(task, copied);
            AssertFalse(task.Attachments.Contains(copied), "移除引用失败");
            AssertFalse(File.Exists(copiedPath), "文件应在磁盘上保持删除状态");
        }

        private static async Task AttachmentOrphanCleanup()
        {
            var paths = new AppPaths(NewTempDir("orphans"));
            var recycled = new List<string>();
            var service = new AttachmentService(paths, null, file => { recycled.Add(file); File.Delete(file); });
            var task = new TaskItem { Title = "任务" };
            var sourceDir = NewTempDir("orphan-src");
            var source = Path.Combine(sourceDir, "保留.txt");
            File.WriteAllText(source, "keep", Encoding.UTF8);
            await service.AddFilesAsync(task, new[] { source }, AttachmentMode.Copied);
            var referenced = service.GetFullPath(task, task.Attachments[0]);

            var folder = service.EnsureTaskFolder(task.Id);
            var orphan = Path.Combine(folder, "孤儿.txt");
            File.WriteAllText(orphan, "orphan", Encoding.UTF8);

            var candidates = service.FindOrphans(new[] { task });
            AssertEqual(1, candidates.Count, "孤儿数量");
            var result = await service.CleanupOrphansAsync(candidates);
            AssertEqual(1, result.Deleted, "清理数量");
            AssertFalse(File.Exists(orphan), "孤儿文件未删除");
            AssertTrue(File.Exists(referenced), "引用文件被误删");
            AssertEqual(1, recycled.Count, "回收站调用次数");
        }

        private static async Task AttachmentRelocate()
        {
            var paths = new AppPaths(NewTempDir("relocate"));
            var service = new AttachmentService(paths, null, file => File.Delete(file));
            var task = new TaskItem { Title = "重定位" };
            var dir = NewTempDir("relocate-src");
            var oldPath = Path.Combine(dir, "旧文件.txt");
            var newPath = Path.Combine(dir, "新文件.txt");
            File.WriteAllText(oldPath, "old", Encoding.UTF8);
            File.WriteAllText(newPath, "new content", Encoding.UTF8);
            var result = await service.AddFilesAsync(task, new[] { oldPath }, AttachmentMode.Linked);
            var attachment = result.Added[0];
            File.Delete(oldPath);
            service.UpdateAttachmentStatus(task, attachment);
            AssertTrue(attachment.IsMissing, "链接缺失状态");

            await service.RelocateAsync(task, attachment, newPath);
            AssertFalse(attachment.IsMissing, "重定位后仍缺失");
            AssertEqual(Path.GetFullPath(newPath), attachment.LinkedPath, "链接路径未更新");
            AssertEqual("新文件.txt", attachment.OriginalName, "文件名未更新");

            var copiedSource = Path.Combine(dir, "资料.bin");
            File.WriteAllBytes(copiedSource, new byte[] { 1, 2, 3, 4 });
            var copied = (await service.AddFilesAsync(task, new[] { copiedSource }, AttachmentMode.Copied)).Added[0];
            var copiedTarget = Path.Combine(dir, "替换.bin");
            File.WriteAllBytes(copiedTarget, new byte[] { 9, 9, 9, 9, 9 });
            await service.RelocateAsync(task, copied, copiedTarget);
            AssertEqual(5L, copied.SizeBytes, "重定位复制大小");
            AssertTrue(File.Exists(service.GetFullPath(task, copied)), "重定位复制目标不存在");
        }

        private static async Task BackupRoundTrip()
        {
            var root = NewTempDir("backup-data");
            var paths = new AppPaths(root);
            var repository = new TaskRepository(paths);
            var attachments = new AttachmentService(paths, null, file => File.Delete(file));
            var backups = new BackupService(paths, repository, attachments);

            var data = SeedDataFactory.Create(new DateTime(2026, 10, 26, 10, 0, 0));
            var task = data.Tasks[0];
            var sourceDir = NewTempDir("backup-src");
            var source = Path.Combine(sourceDir, "报告.txt");
            File.WriteAllText(source, "backup content", Encoding.UTF8);
            await attachments.AddFilesAsync(task, new[] { source }, AttachmentMode.Copied);

            var zip = Path.Combine(NewTempDir("backup-out"), "backup.zip");
            var exported = await backups.ExportAsync(zip, data);
            AssertTrue(File.Exists(zip), "备份文件未生成");
            AssertEqual(1, exported.FileCount, "备份文件数");

            using (var plan = await backups.InspectAsync(zip))
            {
                AssertEqual(data.Tasks.Count, plan.Data.Tasks.Count, "导入任务数");
                AssertEqual(1, plan.FileCount, "导入文件数");
                AssertTrue(plan.Data.Tasks[0].Attachments.Count > 0, "导入附件为空");

                var originalRelative = task.Attachments[0].RelativePath;
                var originalPath = Path.Combine(attachments.GetTaskFolder(task.Id), originalRelative);
                var errors = await backups.ApplyImportAsync(plan);
                AssertEqual(0, errors.Count, "恢复错误");
                var restored = plan.Data.Tasks[0].Attachments.First(x => x.Mode == AttachmentMode.Copied);
                var restoredPath = Path.Combine(attachments.GetTaskFolder(plan.Data.Tasks[0].Id), restored.RelativePath);
                AssertTrue(File.Exists(restoredPath), "恢复后附件不存在");
                AssertEqual("backup content", File.ReadAllText(restoredPath, Encoding.UTF8), "恢复文件内容");
                AssertTrue(File.Exists(originalPath), "恢复不应覆盖当前资料库文件");
                AssertTrue(!string.Equals(originalRelative, restored.RelativePath, StringComparison.OrdinalIgnoreCase),
                    "恢复时发生重名文件覆盖");
            }
        }

        private static Task BackupRejectsZipSlip()
        {
            var root = NewTempDir("zipslip");
            var paths = new AppPaths(root);
            var repository = new TaskRepository(paths);
            var attachments = new AttachmentService(paths, null, file => File.Delete(file));
            var backups = new BackupService(paths, repository, attachments);
            var zip = Path.Combine(NewTempDir("zipslip-out"), "evil.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("../evil.txt");
                using (var writer = new StreamWriter(entry.Open()))
                {
                    writer.Write("evil");
                }
            }

            var threw = false;
            try
            {
                backups.InspectAsync(zip).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                threw = ex is InvalidDataException || ex.InnerException is InvalidDataException;
            }

            AssertTrue(threw, "zip-slip 未被拒绝");
            return Task.CompletedTask;
        }

        private static async Task FileBoxStorage()
        {
            var dataRoot = NewTempDir("fileboxes-data");
            var sourceRoot = NewTempDir("fileboxes-source");
            var sourceFile = Path.Combine(sourceRoot, "报告.txt");
            File.WriteAllText(sourceFile, "hello box", Encoding.UTF8);
            var linkedFile = Path.Combine(sourceRoot, "外链.md");
            File.WriteAllText(linkedFile, "# link", Encoding.UTF8);

            var paths = new AppPaths(dataRoot);
            paths.EnsureDirectories();
            var service = new FileBoxService(paths);
            var box = new FileBox { Name = "测试收纳盒", SourceFolder = sourceRoot };
            var copied = service.AddFiles(box, new[] { sourceFile }, false);
            AssertEqual(1, copied.Added.Count, "复制文件数");
            var stored = service.GetFullPath(box, box.Items[0]);
            AssertTrue(File.Exists(stored), "复制文件不存在");
            AssertEqual("hello box", File.ReadAllText(stored, Encoding.UTF8), "复制内容");

            var linked = service.AddFiles(box, new[] { linkedFile }, true);
            AssertEqual(1, linked.Added.Count, "链接文件数");
            AssertTrue(box.Items.Any(x => x.IsLinked && x.LinkedPath == linkedFile), "链接路径未保存");

            var syncedFile = Path.Combine(sourceRoot, "同步.txt");
            File.WriteAllText(syncedFile, "sync", Encoding.UTF8);
            var synced = service.SyncSourceFolder(box);
            AssertTrue(synced.Added.Any(x => x.DisplayName == "同步.txt"), "同步未加入新文件");

            AssertTrue(service.UndoLastAdd(box), "撤销同步失败");
            AssertTrue(box.Items.All(x => x.DisplayName != "同步.txt"), "撤销后仍存在同步文件");

            var data = new AppData
            {
                FileBoxes = new System.Collections.ObjectModel.ObservableCollection<FileBox> { box }
            };
            var json = DataSerializer.Serialize(data);
            var clone = DataSerializer.Deserialize<AppData>(json);
            AssertEqual(1, clone.FileBoxes.Count, "收纳盒未序列化");
            AssertEqual(2, clone.FileBoxes[0].Items.Count, "收纳盒文件数量");
            AssertEqual("测试收纳盒", clone.FileBoxes[0].Name, "收纳盒名称");
            AssertTrue(clone.FileBoxes[0].Items.Any(x => x.IsLinked), "链接状态未序列化");

            var scoreItem = new FileBoxItem
            {
                DisplayName = "乐谱.mscz",
                OriginalName = "乐谱.mscz",
                Extension = ".mscz"
            };
            AssertEqual("score", scoreItem.CategoryKey, "MSCZ 类型分类");
            AssertEqual("乐谱", scoreItem.CategoryLabel, "MSCZ 类型名称");
            AssertTrue(scoreItem.IsScore, "MSCZ 未识别为乐谱");
        }

        private static async Task ScorePreviewAndMetadata()
        {
            var dataRoot = NewTempDir("score-preview");
            var archivePath = Path.Combine(dataRoot, "测试乐谱.mscz");
            var png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
            {
                var thumbnail = archive.CreateEntry("Thumbnails/thumbnail.png");
                using (var stream = thumbnail.Open())
                {
                    stream.Write(png, 0, png.Length);
                }

                var score = archive.CreateEntry("测试乐谱.mscx");
                using (var stream = score.Open())
                {
                    var xml = Encoding.UTF8.GetBytes(
                        "<museScore><Score>" +
                        "<metaTag name=\"workTitle\">测试乐谱</metaTag>" +
                        "<metaTag name=\"composer\">测试作曲</metaTag>" +
                        "<metaTag name=\"arranger\">测试编曲</metaTag>" +
                        "</Score></museScore>");
                    stream.Write(xml, 0, xml.Length);
                }
            }

            var info = ScorePreviewService.GetPreview(archivePath, dataRoot);
            AssertTrue(info != null, "乐谱预览信息为空");
            AssertTrue(File.Exists(info.ThumbnailPath), "乐谱缩略图未提取");
            AssertEqual("测试乐谱", info.Title, "乐谱标题");
            AssertEqual("测试作曲", info.Composer, "乐谱作曲");
            AssertEqual("测试编曲", info.Arranger, "乐谱编曲");
            AssertTrue(info.Summary.Contains("测试乐谱"), "乐谱摘要缺少标题");
            AssertTrue(ScorePreviewService.GetThumbnailPath(archivePath, dataRoot) == info.ThumbnailPath,
                "乐谱缩略图缓存不一致");
            await Task.CompletedTask;
        }

        private static async Task AiTaskParsing()
        {
            const string content =
                "```json\n" +
                "[{\"title\":\"打包书籍\",\"notes\":\"按房间分类装箱\",\"dueDate\":\"2026-11-05\"," +
                "\"dueTime\":\"20:00\",\"priority\":\"high\",\"tags\":[\"搬家\",\"#整理\"]," +
                "\"subtasks\":[\"清空书架\",\"标记纸箱\"]}," +
                "{\"title\":\"预约搬家车辆\",\"dueDate\":null,\"dueTime\":\"\",\"priority\":\"normal\"," +
                "\"tags\":[],\"subtasks\":[]}]\n```";
            var tasks = AiTaskService.ParseTasks(content);
            AssertEqual(2, tasks.Count, "AI 任务数量");
            AssertEqual("打包书籍", tasks[0].Title, "AI 任务标题");
            AssertEqual("2026-11-05", tasks[0].DueDate?.ToString("yyyy-MM-dd"), "AI 任务日期");
            AssertEqual("20:00", tasks[0].DueTime, "AI 任务时间");
            AssertEqual(TaskPriority.High, tasks[0].Priority, "AI 任务优先级");
            AssertTrue(tasks[0].Tags.Contains("整理"), "AI 任务标签");
            AssertEqual(2, tasks[0].Subtasks.Count, "AI 子任务数量");
            AssertEqual(TaskPriority.Normal, tasks[1].Priority, "AI 普通优先级");
            AssertEqual(null, tasks[1].DueDate, "AI 空日期");

            AssertEqual("https://api.deepseek.com/v1/chat/completions",
                AiTaskService.NormalizeEndpoint("https://api.deepseek.com"), "AI 接口地址补全");
            AssertEqual("http://localhost:11434/v1/chat/completions",
                AiTaskService.NormalizeEndpoint("localhost:11434"), "AI 本地接口补全");
            await Task.CompletedTask;
        }

        private static async Task AiSettingsKeyRoundTrip()
        {
            var settings = new AppSettings { AiApiKey = "sk-test-123456" };
            var json = DataSerializer.Serialize(new AppData { Settings = settings });
            AssertTrue(!json.Contains("sk-test-123456"), "AI API Key 不应以明文写入数据文件");
            var clone = DataSerializer.Deserialize<AppData>(json);
            AssertEqual("sk-test-123456", clone.Settings.AiApiKey, "AI API Key 回读");
            AssertEqual("https://api.deepseek.com/v1/chat/completions",
                clone.Settings.AiEndpoint, "AI 默认接口地址");
            AssertEqual("deepseek-chat", clone.Settings.AiModel, "AI 默认模型");
            await Task.CompletedTask;
        }

        private static async Task FlowEngineActions()
        {
            var dataRoot = NewTempDir("flow-data");
            var sourceRoot = NewTempDir("flow-source");
            var source = Path.Combine(sourceRoot, "invoice-2026.txt");
            File.WriteAllText(source, "amount: 42", Encoding.UTF8);
            var paths = new AppPaths(dataRoot);
            paths.EnsureDirectories();
            var boxes = new System.Collections.ObjectModel.ObservableCollection<FileBox>();
            var boxService = new FileBoxService(paths);
            var box = new FileBox { Name = "发票" };
            boxes.Add(box);
            var flows = new System.Collections.ObjectModel.ObservableCollection<FlowDefinition>();
            var engine = new FlowService(flows, boxService, () => boxes,
                id => boxes.FirstOrDefault(x => x.Id == id), b => boxes.Add(b), () => { });
            try
            {
                var flow = new FlowDefinition { Name = "发票整理", TriggerType = FlowTriggerType.Manual };
                flow.Actions.Add(new FlowAction
                {
                    Type = FlowActionType.IfCondition,
                    ConditionField = FlowConditionField.FileName,
                    ConditionOperation = FlowConditionOperation.Contains,
                    ConditionValue = "invoice"
                });
                flow.Actions.Add(new FlowAction
                {
                    Type = FlowActionType.MapFile,
                    DestinationContainerId = box.Id
                });
                flows.Add(flow);
                var result = engine.Run(flow, source);
                AssertTrue(result.Success, "Flow 未成功：" + result.Message);
                AssertEqual(1, box.Items.Count, "Flow 收入收纳盒数量");
                AssertTrue(box.Items[0].DisplayName.Contains("invoice"), "Flow 收入文件不正确");
                AssertTrue(flow.LastRunAt.HasValue, "Flow 最后运行时间");

                flow.Actions[0].ConditionValue = "not-match";
                engine.Run(flow, source);
                AssertEqual(1, box.Items.Count, "停止后不应重复收入");

                var data = new AppData { Flows = flows };
                data.MergedHosts.Add(new MergedHost { Name = "合并测试" });
                data.MergedHosts[0].MemberBoxIds.Add(box.Id);
                var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
                AssertEqual(1, clone.Flows.Count, "Flow 未序列化");
                AssertEqual(2, clone.Flows[0].Actions.Count, "Flow 节点未序列化");
                AssertEqual(1, clone.MergedHosts.Count, "合并宿主未序列化");
                AssertEqual(1, clone.MergedHosts[0].MemberBoxIds.Count, "合并宿主成员未序列化");
            }
            finally
            {
                engine.Dispose();
            }
        }

        private static async Task AttachmentFileBoxBridge()
        {
            var dataRoot = NewTempDir("bridge-data");
            var sourceRoot = NewTempDir("bridge-source");
            var source = Path.Combine(sourceRoot, "bridge.txt");
            File.WriteAllText(source, "bridge", Encoding.UTF8);
            var paths = new AppPaths(dataRoot);
            paths.EnsureDirectories();
            var attachments = new AttachmentService(paths);
            var task = new TaskItem { Title = "附件来源任务" };
            var add = await attachments.AddFilesAsync(task, new[] { source }, AttachmentMode.Copied);
            AssertEqual(1, add.Added.Count, "任务附件复制失败");
            var attachmentPath = attachments.GetFullPath(task, add.Added[0]);
            AssertTrue(File.Exists(attachmentPath), "任务附件路径不存在");

            var boxes = new FileBoxService(paths);
            var box = new FileBox { Name = "附件收纳盒" };
            var boxAdd = boxes.AddFiles(box, new[] { attachmentPath }, false);
            AssertEqual(1, boxAdd.Added.Count, "附件加入收纳盒失败");
            var boxPath = boxes.GetFullPath(box, box.Items[0]);
            AssertTrue(File.Exists(boxPath), "收纳盒文件不存在");

            var target = new TaskItem { Title = "目标任务" };
            var reverse = await attachments.AddFilesAsync(target, new[] { boxPath }, AttachmentMode.Copied);
            AssertEqual(1, reverse.Added.Count, "收纳盒文件添加为任务附件失败");
            AssertTrue(File.Exists(attachments.GetFullPath(target, reverse.Added[0])), "目标附件路径不存在");
        }

        private static Task FocusSessionRoundTrip()
        {
            var start = new DateTime(2026, 10, 31, 9, 0, 0);
            var session = new FocusSession
            {
                StartedAt = start,
                EndedAt = start.AddMinutes(20),
                DurationSeconds = 20 * 60,
                Mode = FocusMode.Pomodoro,
                TaskTitle = "写文档"
            };
            AssertEqual("20m", session.DurationLabel, "专注时长标签");
            AssertEqual("09:00 - 09:20", session.TimeRange, "专注时间段");
            AssertEqual("6h 47m", FocusSession.DurationLabelOf(6 * 3600 + 47 * 60), "总时长标签");
            AssertEqual("1m", FocusSession.DurationLabelOf(10), "短时长标签");

            var data = new AppData();
            data.FocusSessions.Add(session);
            var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
            AssertEqual(1, clone.FocusSessions.Count, "专注记录未序列化");
            AssertEqual(20 * 60, clone.FocusSessions[0].DurationSeconds, "专注时长未序列化");
            AssertEqual("写文档", clone.FocusSessions[0].TaskTitle, "专注任务未序列化");
            return Task.CompletedTask;
        }

        private static Task SubtaskDetailsRoundTrip()
        {
            var task = MakeTask("带子任务", DateTime.Today, false);
            var subtask = new Subtask
            {
                Title = "整理素材",
                Details = "<p>第一段 <strong>重点</strong></p>",
                DetailsPlain = "第一段 重点"
            };
            task.Subtasks.Add(subtask);
            var data = new AppData();
            data.Tasks.Add(task);
            var clone = DataSerializer.Deserialize<AppData>(DataSerializer.Serialize(data));
            AssertEqual(1, clone.Tasks[0].Subtasks.Count, "子任务数量");
            AssertEqual("<p>第一段 <strong>重点</strong></p>", clone.Tasks[0].Subtasks[0].Details, "子任务富文本详情");
            AssertEqual("第一段 重点", clone.Tasks[0].Subtasks[0].DetailsPlain, "子任务详情纯文本");
            AssertTrue(clone.Tasks[0].Subtasks[0].HasDetails, "子任务详情标记");
            return Task.CompletedTask;
        }

        private static Task ParentCompletionCascades()
        {
            var task = MakeTask("父任务", DateTime.Today, false);
            var parent = new Subtask { Title = "一级" };
            var child = new Subtask { Title = "二级" };
            parent.Children.Add(child);
            task.Subtasks.Add(parent);

            task.IsCompleted = true;

            AssertTrue(parent.IsDone, "一级子任务应随父任务完成");
            AssertTrue(child.IsDone, "二级子任务应随一级完成");
            return Task.CompletedTask;
        }

        private static TaskItem MakeTask(string title, DateTime? dueDate, bool completed, DateTime? completedAt = null)
        {
            return new TaskItem
            {
                Title = title,
                DueDate = dueDate,
                IsCompleted = completed,
                CompletedAt = completedAt,
                CreatedAt = DateTime.Now
            };
        }

        private static string NewTempDir(string prefix)
        {
            var path = Path.Combine(
                Path.GetTempPath(),
                "TaskPupuTests",
                prefix + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            TempDirectories.Add(path);
            return path;
        }

        private static void CleanupTempDirectories()
        {
            foreach (var directory in TempDirectories.OrderByDescending(x => x.Length))
            {
                try
                {
                    if (Directory.Exists(directory))
                    {
                        Directory.Delete(directory, true);
                    }
                }
                catch
                {
                    // Best effort.
                }
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new AssertionException(message);
            }
        }

        private static void AssertFalse(bool condition, string message)
        {
            AssertTrue(!condition, message);
        }

        private static void AssertNull(object value, string message)
        {
            AssertTrue(value == null, message);
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new AssertionException(message + "（期望：" + expected + "，实际：" + actual + "）");
            }
        }

        private sealed class AssertionException : Exception
        {
            public AssertionException(string message) : base(message)
            {
            }
        }
    }
}

