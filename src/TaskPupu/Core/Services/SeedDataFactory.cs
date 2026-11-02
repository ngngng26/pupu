using System;
using System.Linq;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public static class SeedDataFactory
    {
        public static AppData Create(DateTime? now = null)
        {
            var today = (now ?? DateTime.Now).Date;
            var data = new AppData
            {
                SeededAt = DateTime.Now,
                Settings = new AppSettings()
            };

            var work = new TaskList { Name = "工作", Color = "#E8663C" };
            var life = new TaskList { Name = "生活", Color = "#5F8D6B" };
            var study = new TaskList { Name = "学习", Color = "#5B7FA3" };
            data.Lists.Add(work);
            data.Lists.Add(life);
            data.Lists.Add(study);

            var report = new TaskItem
            {
                Title = "完成产品周报",
                Notes = "把本周数据、下周计划和风险点写进周报，发送给团队。",
                ListId = work.Id,
                DueDate = today,
                DueTime = "18:00",
                Priority = TaskPriority.High,
                CreatedAt = DateTime.Now.AddDays(-2),
                UpdatedAt = DateTime.Now.AddHours(-3)
            };
            report.Tags.Add("周报");
            report.Tags.Add("重点");
            report.Subtasks.Add(new Subtask { Title = "整理本周数据", IsDone = true });
            report.Subtasks.Add(new Subtask { Title = "写总结与计划", IsDone = true });
            report.Subtasks.Add(new Subtask { Title = "发送给团队", IsDone = false });

            var plant = new TaskItem
            {
                Title = "给绿萝浇水",
                ListId = life.Id,
                DueDate = today,
                Priority = TaskPriority.Normal,
                CreatedAt = DateTime.Now.AddDays(-1),
                UpdatedAt = DateTime.Now.AddHours(-1)
            };

            var dentist = new TaskItem
            {
                Title = "预约牙医",
                Notes = "上次洗牙已经半年了，记得问一下周末有没有号。",
                ListId = life.Id,
                DueDate = today.AddDays(-1),
                Priority = TaskPriority.High,
                CreatedAt = DateTime.Now.AddDays(-4),
                UpdatedAt = DateTime.Now.AddDays(-2)
            };

            var reading = new TaskItem
            {
                Title = "读《深度工作》30 页",
                ListId = study.Id,
                DueDate = today.AddDays(1),
                DueTime = "21:00",
                Priority = TaskPriority.Normal,
                CreatedAt = DateTime.Now.AddDays(-1),
                UpdatedAt = DateTime.Now.AddHours(-5)
            };
            reading.Tags.Add("阅读");

            var desk = new TaskItem
            {
                Title = "整理桌面",
                Notes = "把散落的文件归档，留出一块干净的工作区。",
                Priority = TaskPriority.Low,
                CreatedAt = DateTime.Now.AddDays(-3),
                UpdatedAt = DateTime.Now.AddDays(-3)
            };

            var milk = new TaskItem
            {
                Title = "买牛奶",
                ListId = life.Id,
                IsCompleted = true,
                CompletedAt = DateTime.Now.AddHours(-2),
                CreatedAt = DateTime.Now.AddDays(-1),
                UpdatedAt = DateTime.Now.AddHours(-2)
            };

            data.Tasks.Add(report);
            data.Tasks.Add(plant);
            data.Tasks.Add(dentist);
            data.Tasks.Add(reading);
            data.Tasks.Add(desk);
            data.Tasks.Add(milk);

            return data;
        }

        public static void EnsureSeeded(AppData data, DateTime? now = null)
        {
            if (data == null)
            {
                return;
            }

            if (data.Lists.Count == 0)
            {
                data.Lists.Add(new TaskList { Name = "工作", Color = "#E8663C" });
                data.Lists.Add(new TaskList { Name = "生活", Color = "#5F8D6B" });
                data.Lists.Add(new TaskList { Name = "学习", Color = "#5B7FA3" });
            }

            data.SeededAt = data.SeededAt ?? (now ?? DateTime.Now);
        }
    }
}
