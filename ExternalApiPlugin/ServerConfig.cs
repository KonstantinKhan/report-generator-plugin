using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ExternalApiPlugin
{
    [DataContract]
    internal class ServerConfig
    {
        private const string FileName = "server-config.json";
        private const string DefaultGroupSpecificationEndpoint = "group-specifications/{versionId}";
        private const string DefaultPurchasedItemsEndpoint = "purchased-items/{versionId}";
        private const string DefaultSpecificationsListEndpoint = "specification-lists/{versionId}";

        [DataMember(Name = "baseUrl")]
        public string BaseUrl { get; set; }

        [DataMember(Name = "specificationEndpoint")]
        public string SpecificationEndpoint { get; set; }

        // Ключа может не быть в конфигах, установленных до появления групповых отчётов: тогда остаётся значение по умолчанию.
        [DataMember(Name = "groupSpecificationEndpoint")]
        public string GroupSpecificationEndpoint { get; set; } = DefaultGroupSpecificationEndpoint;

        [DataMember(Name = "purchasedItemsEndpoint")]
        public string PurchasedItemsEndpoint { get; set; } = DefaultPurchasedItemsEndpoint;

        [DataMember(Name = "specificationListEndpoint")]
        public string SpecificationsListEndpoint { get; set; } = DefaultSpecificationsListEndpoint;

        [DataMember(Name = "reportDownloadEndpoint")]
        public string ReportDownloadEndpoint { get; set; } = "reports/{reportId}";

        [DataMember(Name = "healthEndpoint")]
        public string HealthEndpoint { get; set; }

        [DataMember(Name = "timeoutSeconds")]
        public int TimeoutSeconds { get; set; } = 30;

        public Uri BuildReportUrl(long versionId, ReportType reportType)
        {
            string endpoint;
            switch (reportType)
            {
                case ReportType.SpecificationWithPZ:
                case ReportType.SpecificationWithoutPZ:
                    endpoint = SpecificationEndpoint;
                    break;
                case ReportType.GroupSpecificationWithPZ:
                case ReportType.GroupSpecificationWithoutPZ:
                    endpoint = GroupSpecificationEndpoint;
                    break;
                case ReportType.PurchasedItemsWithPZ:
                case ReportType.PurchasedItemsWithoutPZ:
                    endpoint = PurchasedItemsEndpoint;
                    break;
                case ReportType.SpecificationsListWithPZ:
                case ReportType.SpecificationsListWithoutPZ:
                    endpoint = SpecificationsListEndpoint;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reportType), reportType, "Для этого типа отчёта нет эндпоинта на сервере");
            }

            var path = endpoint.Replace("{versionId}", versionId.ToString());
            var baseUri = new Uri(new Uri(BaseUrl), path);

            var withCustomerRepresentative = reportType == ReportType.SpecificationWithPZ
                || reportType == ReportType.GroupSpecificationWithPZ
                || reportType == ReportType.PurchasedItemsWithPZ
                || reportType == ReportType.SpecificationsListWithPZ;
            var customerRepresentative = withCustomerRepresentative ? "true" : "false";
            var uriBuilder = new UriBuilder(baseUri)
            {
                Query = $"customerRepresentative={customerRepresentative}"
            };

            return uriBuilder.Uri;
        }

        public Uri BuildReportDownloadUrl(string reportId)
        {
            var path = ReportDownloadEndpoint.Replace("{reportId}", Uri.EscapeDataString(reportId));
            return new Uri(new Uri(BaseUrl), path);
        }

        [OnDeserializing]
        private void SetDefaults(StreamingContext context)
        {
            // DataContractJsonSerializer skips property initializers.
            TimeoutSeconds = 30;
            ReportDownloadEndpoint = "reports/{reportId}";
        }

        public static ServerConfig Load()
        {
            var assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            var path = Path.Combine(assemblyDir ?? string.Empty, FileName);

            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Не найден конфиг сервера: {path}", path);
            }

            var json = File.ReadAllText(path);
            ServerConfig config;
            using (var input = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                config = (ServerConfig)new DataContractJsonSerializer(typeof(ServerConfig)).ReadObject(input);
            }

            if (config == null || string.IsNullOrWhiteSpace(config.BaseUrl) || string.IsNullOrWhiteSpace(config.SpecificationEndpoint))
            {
                throw new InvalidDataException($"Некорректный конфиг сервера: {path}");
            }

            // Явный null или пустая строка вместо ключа — откат к значению по умолчанию, загрузка не ломается.
            if (string.IsNullOrWhiteSpace(config.GroupSpecificationEndpoint))
            {
                config.GroupSpecificationEndpoint = DefaultGroupSpecificationEndpoint;
            }

            if (string.IsNullOrWhiteSpace(config.PurchasedItemsEndpoint))
            {
                config.PurchasedItemsEndpoint = DefaultPurchasedItemsEndpoint;
            }

            if (string.IsNullOrWhiteSpace(config.SpecificationsListEndpoint))
            {
                config.SpecificationsListEndpoint = DefaultSpecificationsListEndpoint;
            }

            return config;
        }
    }
}
