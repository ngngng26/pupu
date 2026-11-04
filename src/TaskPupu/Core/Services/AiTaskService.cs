using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    /// <summary>
    /// Calls an OpenAI-compatible chat completions endpoint and turns the
    /// response into task drafts. No provider-specific SDK is required.
    /// </summary>
    public static class AiTaskService
    {
        private const string DefaultEndpoint = "https://api.deepseek.com/v1/chat/completions";
        private const string DefaultModel = "deepseek-chat";
        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };

        public static async Task<AiTaskGenerationResult> GenerateTasksAsync(
            string prompt, AppSettings settings, string listName, CancellationToken cancellationToken)
        {
            var result = new AiTaskGenerationResult();
            if (settings == null)
            {
                result.Error = "AI 设置不可用。";
                return result;
            }

            var text = (prompt ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                result.Error = "请先描述要生成的任务目标。";
                return result;
            }

            var endpoint = NormalizeEndpoint(settings.AiEndpoint);
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                result.Error = "请先在设置中填写 AI 接口地址。";
                return result;
            }

            var request = new ChatRequest
            {
                Model = string.IsNullOrWhiteSpace(settings.AiModel) ? DefaultModel : settings.AiModel.Trim(),
                Temperature = 0.2,
                Messages = new List<ChatMessage>
                {
                    new ChatMessage { Role = "system", Content = BuildSystemPrompt(listName) },
                    new ChatMessage { Role = "user", Content = text }
                }
            };

            try
            {
                var body = Serialize(request);
                using (var message = new HttpRequestMessage(HttpMethod.Post, endpoint))
                {
                    if (!string.IsNullOrWhiteSpace(settings.AiApiKey))
                    {
                        message.Headers.Authorization =
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", settings.AiApiKey.Trim());
                    }

                    message.Content = new StringContent(body, Encoding.UTF8, "application/json");
                    using (var response = await Client.SendAsync(message, cancellationToken).ConfigureAwait(false))
                    {
                        var responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if (!response.IsSuccessStatusCode)
                        {
                            result.Error = ReadApiError(responseText) ??
                                           ("AI 接口返回错误（HTTP " + (int)response.StatusCode + "）。");
                            return result;
                        }

                        var reply = Deserialize<ChatResponse>(responseText);
                        var content = reply?.Choices?.FirstOrDefault()?.Message?.Content;
                        if (string.IsNullOrWhiteSpace(content))
                        {
                            result.Error = reply?.Error?.Message ?? "AI 没有返回内容。";
                            return result;
                        }

                        result.Tasks.AddRange(ParseTasks(content));
                        if (result.Tasks.Count == 0)
                        {
                            result.Error = "AI 没有返回可用的任务，请换个描述再试。";
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                result.Error = "AI 请求超时，请稍后再试。";
            }
            catch (OperationCanceledException)
            {
                result.Error = "已取消生成。";
            }
            catch (Exception ex)
            {
                result.Error = "连接 AI 接口失败：" + ex.Message;
            }

            return result;
        }

        public static string NormalizeEndpoint(string endpoint)
        {
            var value = (endpoint ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return DefaultEndpoint;
            }

            if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                value = (value.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) ||
                         value.StartsWith("127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    ? "http://" + value
                    : "https://" + value;
            }

            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            {
                return string.Empty;
            }

            var path = uri.AbsolutePath.TrimEnd('/');
            if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            {
                return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            }

            if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            {
                return uri.GetLeftPart(UriPartial.Authority) + path + "/chat/completions";
            }

            return path.Length == 0
                ? uri.GetLeftPart(UriPartial.Authority) + "/v1/chat/completions"
                : uri.GetLeftPart(UriPartial.Authority) + path + "/chat/completions";
        }

        public static IReadOnlyList<AiTaskDraft> ParseTasks(string content)
        {
            var drafts = new List<AiTaskDraft>();
            if (string.IsNullOrWhiteSpace(content))
            {
                return drafts;
            }

            var json = ExtractJsonArray(content);
            if (string.IsNullOrWhiteSpace(json))
            {
                return drafts;
            }

            List<TaskDto> items;
            try
            {
                items = Deserialize<List<TaskDto>>(json);
            }
            catch
            {
                return drafts;
            }

            foreach (var item in items ?? new List<TaskDto>())
            {
                var title = (item?.Title ?? string.Empty).Trim();
                if (title.Length == 0)
                {
                    continue;
                }

                var draft = new AiTaskDraft
                {
                    Title = title.Length > 200 ? title.Substring(0, 200) : title,
                    Notes = (item.Notes ?? string.Empty).Trim(),
                    DueDate = ParseDate(item.DueDate),
                    DueTime = DueDateFormatter.NormalizeTime(item.DueTime),
                    Priority = ParsePriority(item.Priority)
                };

                foreach (var tag in (item.Tags ?? new List<string>())
                             .Select(x => (x ?? string.Empty).Trim().TrimStart('#'))
                             .Where(x => x.Length > 0)
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .Take(6))
                {
                    draft.Tags.Add(tag);
                }

                foreach (var subtask in (item.Subtasks ?? new List<string>())
                             .Select(x => (x ?? string.Empty).Trim())
                             .Where(x => x.Length > 0)
                             .Take(10))
                {
                    draft.Subtasks.Add(subtask);
                }

                drafts.Add(draft);
                if (drafts.Count >= 20)
                {
                    break;
                }
            }

            return drafts;
        }

        private static string ExtractJsonArray(string content)
        {
            var text = content.Trim();
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                var firstLine = text.IndexOf('\n');
                if (firstLine >= 0)
                {
                    text = text.Substring(firstLine + 1);
                }

                if (text.EndsWith("```", StringComparison.Ordinal))
                {
                    text = text.Substring(0, text.Length - 3);
                }
            }

            var start = text.IndexOf('[');
            var end = text.LastIndexOf(']');
            return start >= 0 && end > start ? text.Substring(start, end - start + 1) : string.Empty;
        }

        private static DateTime? ParseDate(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0 || string.Equals(text, "null", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var exact))
            {
                return exact;
            }

            return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsed)
                ? parsed.Date
                : (DateTime?)null;
        }

        private static TaskPriority ParsePriority(string value)
        {
            switch ((value ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "high":
                case "urgent":
                case "高":
                case "重要":
                    return TaskPriority.High;
                case "normal":
                case "medium":
                case "中":
                case "普通":
                    return TaskPriority.Normal;
                case "low":
                case "低":
                    return TaskPriority.Low;
                default:
                    return TaskPriority.None;
            }
        }

        private static string BuildSystemPrompt(string listName)
        {
            var now = DateTime.Now;
            return "你是一个擅长拆解任务的中文规划助手。请把用户的目标拆成可执行的具体任务。" +
                   "只输出一个 JSON 数组，不要输出 Markdown、代码围栏或解释文字。" +
                   "每个数组元素必须包含字段：title、notes、dueDate、dueTime、priority、tags、subtasks。" +
                   "title 是简短的任务标题；notes 是补充说明，可以为空；" +
                   "dueDate 使用 yyyy-MM-dd，无法确定时用 null；dueTime 使用 HH:mm，无法确定时用空字符串；" +
                   "priority 只能是 high、normal、low、none 之一；" +
                   "tags 是 0 到 4 个短标签；subtasks 是 0 到 8 个可执行子步骤。" +
                   "最多生成 12 个任务，按执行顺序排列；不要编造用户没有提供的关键事实。" +
                   "当前时间：" + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                   "，目标清单：" + (string.IsNullOrWhiteSpace(listName) ? "收集箱" : listName.Trim()) + "。";
        }

        private static string ReadApiError(string responseText)
        {
            try
            {
                var response = Deserialize<ChatResponse>(responseText);
                return response?.Error?.Message;
            }
            catch
            {
                return null;
            }
        }

        private static string Serialize<T>(T value)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static T Deserialize<T>(string json)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? string.Empty)))
            {
                return (T)serializer.ReadObject(stream);
            }
        }

        [DataContract]
        private sealed class ChatRequest
        {
            [DataMember(Name = "model")]
            public string Model { get; set; }

            [DataMember(Name = "messages")]
            public List<ChatMessage> Messages { get; set; }

            [DataMember(Name = "temperature")]
            public double Temperature { get; set; }
        }

        [DataContract]
        private sealed class ChatMessage
        {
            [DataMember(Name = "role")]
            public string Role { get; set; }

            [DataMember(Name = "content")]
            public string Content { get; set; }
        }

        [DataContract]
        private sealed class ChatResponse
        {
            [DataMember(Name = "choices")]
            public List<ChatChoice> Choices { get; set; }

            [DataMember(Name = "error")]
            public ApiError Error { get; set; }
        }

        [DataContract]
        private sealed class ChatChoice
        {
            [DataMember(Name = "message")]
            public ChatMessage Message { get; set; }
        }

        [DataContract]
        private sealed class ApiError
        {
            [DataMember(Name = "message")]
            public string Message { get; set; }
        }

        [DataContract]
        private sealed class TaskDto
        {
            [DataMember(Name = "title")]
            public string Title { get; set; }

            [DataMember(Name = "notes")]
            public string Notes { get; set; }

            [DataMember(Name = "dueDate")]
            public string DueDate { get; set; }

            [DataMember(Name = "dueTime")]
            public string DueTime { get; set; }

            [DataMember(Name = "priority")]
            public string Priority { get; set; }

            [DataMember(Name = "tags")]
            public List<string> Tags { get; set; }

            [DataMember(Name = "subtasks")]
            public List<string> Subtasks { get; set; }
        }
    }
}
