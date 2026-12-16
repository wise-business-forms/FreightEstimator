using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AuthenticationServer.Models.Services
{
    /// <summary>One Quote in the dev-only Recent Quotes panel: who asked, when, and the Plant page form fields it maps to.</summary>
    public class RecentQuote
    {
        public Guid QuoteId;
        public string Consumer;
        public DateTime When;
        public string Summary;
        /// <summary>The Plant page form field names (as posted) and the values to fill them with. Only fields the Quote carried.</summary>
        public Dictionary<string, string> Fields = new Dictionary<string, string>();
        /// <summary>False when the logged request cannot be turned into form fields; the panel lists it but it cannot be clicked.</summary>
        public bool Mappable;
    }

    /// <summary>
    /// Recent Quotes (docs/glossary.md): the latest Quotes for a plant from the FreightEstimator database, each turned into the Plant
    /// page's form fields. Read-only. Quotes are logged in three shapes (the Plant page, the Quote API, CostPlus); each has a mapping.
    /// </summary>
    public static class RecentQuotes
    {
        public static List<RecentQuote> ForPlant(string plantCode, int take = 25)
        {
            List<RecentQuote> quotes = new List<RecentQuote>();
            using (SqlConnection conn = new SqlConnection(Configuration.FreightEstimatorSqlConnection))
            using (SqlCommand cmd = new SqlCommand(
                "SELECT TOP (@take) q.QuoteId, c.Name, q.CreatedDate, q.RequestJson FROM dbo.Quote q " +
                "JOIN dbo.Consumer c ON c.ConsumerId = q.ConsumerId WHERE q.PlantCode = @plant ORDER BY q.CreatedDate DESC", conn))
            {
                cmd.Parameters.AddWithValue("@take", take);
                cmd.Parameters.AddWithValue("@plant", plantCode);
                conn.Open();
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        RecentQuote q = Parse(r.GetString(1), r.GetString(3));
                        q.QuoteId = r.GetGuid(0);
                        q.When = r.GetDateTime(2);
                        quotes.Add(q);
                    }
                }
            }
            return quotes;
        }

        public static RecentQuote Parse(string consumer, string requestJson)
        {
            RecentQuote q = new RecentQuote { Consumer = consumer, Summary = string.Empty };
            JObject o;
            try { o = JObject.Parse(requestJson ?? string.Empty); }
            catch (Exception) { return q; }

            if (o["destination"] is JObject) MapApi(o, q.Fields);
            else if (o["ToAddress"] != null || o["NumPackages"] != null) MapCostPlus(o, q.Fields);
            else MapPlantPage(o, q.Fields);

            q.Mappable = q.Fields.ContainsKey("number_of_packages") && q.Fields.ContainsKey("package_weight");
            if (!q.Mappable) { q.Fields.Clear(); return q; }

            q.Summary = string.Join(", ", new[] { Get(q.Fields, "Address"), Get(q.Fields, "City"), Get(q.Fields, "State_selection") }.Where(s => s.Length > 0))
                + " · " + q.Fields["number_of_packages"] + " × " + q.Fields["package_weight"] + " lb";
            return q;
        }

        private static string Get(Dictionary<string, string> f, string key) { return f.TryGetValue(key, out string v) ? v : string.Empty; }

        // The Plant page's own record: the form, in the form's names (see QuoteLog.RecordPlantPage).
        private static void MapPlantPage(JObject o, Dictionary<string, string> f)
        {
            Text(o, "Address", f, "Address");
            Text(o, "City", f, "City");
            Text(o, "State", f, "State_selection");
            Text(o, "Zip", f, "Zip");
            Text(o, "Country", f, "Country_selection");
            Number(o, "Packages", f, "number_of_packages");
            Number(o, "PackageWeight", f, "package_weight");
            Number(o, "LastPackageWeight", f, "last_package_weight");
            Text(o, "AcctNum", f, "AcctNum");
            Text(o, "DeliverySignatureRequired", f, "delivery_signature_required_selection");
            Text(o, "IncludeGroundFreight", f, "include_ground_rate_selection");
            Text(o, "IncludeLtl", f, "include_ltl_rate_selection");
            Number(o, "FreightClass", f, "freight_class_selected");
            string pickup = UsablePickupDate((string)o["PickupDate"], DateTime.Today);
            if (pickup != null) f["pick_up_date"] = pickup;
            foreach (string[] flag in Accessorials)
                if ((bool?)o[flag[0]] == true) f[flag[1]] = "true";
        }

        // Logged names and the form's checkbox names, for the accessorials the form has.
        internal static readonly string[][] Accessorials =
        {
            new[] { "NotifyBeforeDelivery", "notify_before_delivery" },
            new[] { "LiftgatePickup", "liftgate_pickup" },
            new[] { "LiftgateDelivery", "liftgate_delivery" },
            new[] { "LimitedAccessPickup", "limited_access_pickup" },
            new[] { "LimitedAccessDelivery", "limited_access_delivery" },
            new[] { "ResidentialPickup", "residential_pickup" },
            new[] { "ResidentialDelivery", "residential_delivery" },
            new[] { "InsidePickup", "inside_pickup" },
            new[] { "InsideDelivery", "inside_delivery" },
            new[] { "SortAndSegregate", "sort_and_segregate" },
            new[] { "StopoffCharge", "stopoff_charge" }
        };

        private static void MapApi(JObject o, Dictionary<string, string> f)
        {
            JObject d = (JObject)o["destination"];
            Text(d, "address", f, "Address");
            Text(d, "city", f, "City");
            Text(d, "state", f, "State_selection");
            Text(d, "postalCode", f, "Zip");
            // The API says "US", the form's country list says "United States": left at the form's default rather than guessed.
            Number(o, "freightClass", f, "freight_class_selected");

            List<decimal> weights = new List<decimal>();
            if (o["packages"] is JArray packages)
                foreach (JToken p in packages)
                {
                    decimal? w = (decimal?)p["weight"];
                    if (w == null) return;
                    weights.Add(w.Value);
                }
            if (weights.Count == 0) return;
            // The form has "every package this weight, and the last one this weight": anything else it cannot say.
            for (int i = 1; i < weights.Count - 1; i++)
                if (weights[i] != weights[0]) return;
            f["number_of_packages"] = weights.Count.ToString(CultureInfo.InvariantCulture);
            f["package_weight"] = weights[0].ToString("0.##", CultureInfo.InvariantCulture);
            if (weights.Count > 1) f["last_package_weight"] = weights[weights.Count - 1].ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void MapCostPlus(JObject o, Dictionary<string, string> f)
        {
            Text(o, "ToAddress", f, "Address");
            Text(o, "ToCity", f, "City");
            Text(o, "ToState", f, "State_selection");
            Text(o, "ToZip", f, "Zip");
            Number(o, "NumPackages", f, "number_of_packages");
            Number(o, "PkgWeight", f, "package_weight");
            Number(o, "LastPkgWeight", f, "last_package_weight");
        }

        private static void Text(JObject o, string from, Dictionary<string, string> f, string to)
        {
            string v = (string)o[from];
            if (!string.IsNullOrWhiteSpace(v)) f[to] = v.Trim();
        }

        private static void Number(JObject o, string from, Dictionary<string, string> f, string to)
        {
            if (o[from] == null || o[from].Type == JTokenType.Null) return;
            decimal v = (decimal)o[from];
            f[to] = v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>A past Quote's pickup date is only worth filling when it is still today or later; otherwise null (keep the form's).</summary>
        public static string UsablePickupDate(string date, DateTime today)
        {
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d)) return null;
            return d.Date >= today.Date ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
        }
    }
}
