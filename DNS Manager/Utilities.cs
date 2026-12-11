using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Web.Script.Serialization;

namespace DNS_Manager
{
    internal sealed class DNSRecord
    {
        public string zone { get; set; }
        public string record { get; set; }
        public string type { get; set; }
        public string value { get; set; }
        public bool editable { get; set; }
        internal IDictionary<string, object> fields { get; set; }
    }

    internal sealed class DreamhostAPI
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private readonly string apiKey;

        internal DreamhostAPI(string key) { apiKey = key; }

        internal IList<DNSRecord> ListRecords(string domain)
        {
            IDictionary<string, object> response = Send("GET", domain, null);
            object raw;
            if (!response.TryGetValue("data", out raw) || !(raw is object[]))
                throw new InvalidOperationException("DreamHost returned an unexpected DNS response.");

            var result = new List<DNSRecord>();
            foreach (object item in (object[])raw)
            {
                var data = item as IDictionary<string, object>;
                if (data == null) continue;
                string name = GetString(data, "name", GetString(data, "record", ""));
                var fields = GetObject(data, "fields");
                string value = GetString(data, "value", FieldValue(data, fields));
                result.Add(new DNSRecord {
                    zone = domain, record = ToFullName(GetString(data, "domain", name), domain),
                    type = GetString(data, "type", ""), value = value,
                    editable = !GetBool(data, "isProtected"), fields = fields
                });
            }
            return result;
        }

        internal void AddRecord(string domain, DNSRecord record, Action<string> progress, Action accepted)
        {
            var fields = record.fields != null ? new Dictionary<string, object>(record.fields) : FieldsFromValue(record.type, record.value);
            var input = new Dictionary<string, object> { { "name", ToRelativeName(record.record, domain) }, { "type", record.type }, { "fields", fields } };
            WaitForTask(Send("POST", domain, new Dictionary<string, object> { { "records", new object[] { input } } }), progress, accepted);
        }

        internal void RemoveRecord(string domain, DNSRecord record, Action<string> progress, Action accepted)
        {
            WaitForTask(Send("DELETE", domain, new Dictionary<string, object> {
                { "record", new Dictionary<string, object> { { "name", ToRelativeName(record.record, domain) }, { "type", record.type }, { "value", record.value } } }
            }), progress, accepted);
        }

        internal void UpdateRecord(string domain, DNSRecord oldRecord, DNSRecord newRecord, Action<string> progress, Action accepted)
        {
            var fields = newRecord.fields != null ? new Dictionary<string, object>(newRecord.fields) : FieldsFromValue(newRecord.type, newRecord.value);
            var replacement = new Dictionary<string, object> { { "name", ToRelativeName(newRecord.record, domain) }, { "type", newRecord.type }, { "fields", fields } };
            WaitForTask(Send("PUT", domain, new Dictionary<string, object> {
                { "currentRecord", new Dictionary<string, object> { { "name", ToRelativeName(oldRecord.record, domain) }, { "type", oldRecord.type }, { "value", oldRecord.value } } },
                { "newRecord", replacement }
            }), progress, accepted);
        }

        private void WaitForTask(IDictionary<string, object> acceptedResponse, Action<string> progress, Action accepted)
        {
            string taskId = GetString(acceptedResponse, "taskId", null);
            if (String.IsNullOrEmpty(taskId)) return;
            if (accepted != null) accepted();
            for (int attempt = 0; attempt < 16; attempt++)
            {
                if (progress != null)
                    progress(attempt == 0
                        ? "DreamHost is processing the change..."
                        : "Still processing DNS change...");
                System.Threading.Thread.Sleep(attempt == 0 ? 30000 : 60000);
                IDictionary<string, object> task = SendPath("GET", "tasks/" + Uri.EscapeDataString(taskId), null);
                string status = GetString(task, "status", "scheduled");
                if (status == "success") return;
                if (status == "failure" || status == "died" || status == "killed" || status == "canceled")
                    throw new InvalidOperationException("DreamHost DNS task " + taskId + " ended with status '" + status + "'.");
            }
            throw new TimeoutException("DreamHost DNS task " + taskId + " is still running. Refresh the record list before retrying.");
        }

        private IDictionary<string, object> Send(string method, string domain, object body)
        {
            return SendPath(method, "dns/" + Uri.EscapeDataString(domain), body);
        }

        private IDictionary<string, object> SendPath(string method, string path, object body)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            using (var client = new HttpClient())
            {
                client.BaseAddress = new Uri("https://api.dreamhost.com/v1/");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (!String.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
                    client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
                var request = new HttpRequestMessage(new HttpMethod(method), path);
                if (body != null) request.Content = new StringContent(Json.Serialize(body), Encoding.UTF8, "application/json");
                HttpResponseMessage response = client.SendAsync(request).GetAwaiter().GetResult();
                string content = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    string message = "DreamHost API error (" + (int)response.StatusCode + " " + response.ReasonPhrase + ")";
                    try { var error = Json.DeserializeObject(content) as IDictionary<string, object>; if (error != null) message = GetString(error, "message", GetString(error, "code", message)); } catch { }
                    throw new InvalidOperationException(message);
                }
                return String.IsNullOrWhiteSpace(content) ? new Dictionary<string, object>() : Json.DeserializeObject(content) as IDictionary<string, object> ?? new Dictionary<string, object>();
            }
        }

        private static string FieldValue(IDictionary<string, object> record, IDictionary<string, object> fields)
        {
            if (fields != null)
            {
                foreach (string key in new[] { "ip", "ipv6", "host", "target", "content", "text", "value", "data", "address" })
                    if (fields.ContainsKey(key)) return Convert.ToString(fields[key]);
                return String.Join(" ", fields.Values.Select(v => Convert.ToString(v)));
            }
            return "";
        }

        private static IDictionary<string, object> FieldsFromValue(string type, string value)
        {
            string key;
            switch ((type ?? "").ToUpperInvariant())
            {
                case "A": key = "ip"; break;
                case "AAAA": key = "ip"; break;
                case "TXT": case "CNAME": case "NS": case "PTR": key = "content"; break;
                case "MX": throw new InvalidOperationException("MX record changes are not supported by the DreamHost API yet.");
                default: throw new InvalidOperationException("Adding " + type + " records is not supported by this application.");
            }
            return new Dictionary<string, object> { { key, value } };
        }

        private static string ToFullName(string name, string domain)
        {
            if (String.IsNullOrEmpty(name) || name == "@") return domain;
            return name.Equals(domain, StringComparison.OrdinalIgnoreCase) || name.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase) ? name : name + "." + domain;
        }
        private static string ToRelativeName(string name, string domain)
        {
            if (name == domain) return "@";
            string suffix = "." + domain;
            return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - suffix.Length) : name;
        }
        private static IDictionary<string, object> GetObject(IDictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v as IDictionary<string, object> : null; }
        private static string GetString(IDictionary<string, object> d, string k, string fallback) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : fallback; }
        private static bool GetBool(IDictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && (v is bool ? (bool)v : Convert.ToString(v) == "1"); }
    }

    internal static class Utilities
    {
        internal static string[] ParseDomains(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return new string[0];
            return value.Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(domain => domain.Trim())
                .Where(domain => domain.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        internal static string SerializeDomains(IEnumerable<string> domains)
        {
            return String.Join(Environment.NewLine, domains);
        }

        internal static string CapitaliseFirstLetter(this string value)
        {
            return String.IsNullOrEmpty(value) ? value : value.Substring(0, 1).ToUpperInvariant() + value.Substring(1);
        }
    }
}
