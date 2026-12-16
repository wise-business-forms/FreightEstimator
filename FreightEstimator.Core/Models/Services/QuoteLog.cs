using System;
using System.Data;
using System.Data.SqlClient;

namespace AuthenticationServer.Models.Services
{
    /// <summary>
    /// Records a Quote the API produced: its Quote ID, the Consumer that asked, and the Reference Number it
    /// supplied (docs/adr/0001, 0002). Per-service Calculated Rates attach to the Quote by QuoteId through
    /// dbo.QuoteServiceCalculation. Additive: nothing here touches the Plant page's logging.
    /// </summary>
    public static class QuoteLog
    {
        public static void Record(Guid quoteId, int consumerId, string referenceNumber, string plantCode, string requestJson)
        {
            using (SqlConnection conn = new SqlConnection(Configuration.FreightEstimatorSqlConnection))
            using (SqlCommand cmd = new SqlCommand("LogQuote", conn) { CommandType = CommandType.StoredProcedure })
            {
                cmd.Parameters.Add("@QuoteId", SqlDbType.UniqueIdentifier).Value = quoteId;
                cmd.Parameters.Add("@ConsumerId", SqlDbType.Int).Value = consumerId;
                cmd.Parameters.Add("@ReferenceNumber", SqlDbType.VarChar, 100).Value = referenceNumber;
                cmd.Parameters.Add("@PlantCode", SqlDbType.VarChar, 10).Value = plantCode;
                cmd.Parameters.Add("@RequestJson", SqlDbType.NVarChar, -1).Value = requestJson;
                conn.Open();
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>The fixed Consumer for quotes asked on the Plant page (WAFE, this web app). It has no API key.</summary>
        public const string PlantPageConsumerName = "WAFE";

        /// <summary>
        /// Records a Plant page (WAFE) Quote under the fixed "WAFE" Consumer so it can be traced like the API's and CostPlus's.
        /// The page collects no Reference Number, so the Quote ID's text stands in for it (it cannot be matched to an Invoice).
        /// Additive and failure-safe: a missing Consumer or an unreachable database must never break a live quote, so any
        /// failure is swallowed and reported only through the return value (true = recorded).
        /// </summary>
        public static bool RecordPlantPage(Shipment shipment)
        {
            try
            {
                string requestJson = Newtonsoft.Json.JsonConvert.SerializeObject(new
                {
                    shipment.PlantId,
                    shipment.Address,
                    shipment.City,
                    State = shipment.State_selection,
                    shipment.Zip,
                    Country = shipment.Country_selection,
                    Packages = shipment.number_of_packages,
                    PackageWeight = shipment.package_weight,
                    LastPackageWeight = shipment.last_package_weight,
                    UserName = shipment.user_name,
                    // The rest of the form, so the dev-only Recent Quotes panel can fill it back in (RecentQuotes.Parse reads these names).
                    shipment.AcctNum,
                    DeliverySignatureRequired = shipment.delivery_signature_required_selection,
                    IncludeGroundFreight = shipment.include_ground_rate_selection,
                    IncludeLtl = shipment.include_ltl_rate_selection,
                    FreightClass = shipment.freight_class_selected,
                    PickupDate = shipment.pick_up_date.ToString("yyyy-MM-dd"),
                    NotifyBeforeDelivery = shipment.notify_before_delivery,
                    LiftgatePickup = shipment.liftgate_pickup,
                    LiftgateDelivery = shipment.liftgate_delivery,
                    LimitedAccessPickup = shipment.limited_access_pickup,
                    LimitedAccessDelivery = shipment.limited_access_delivery,
                    ResidentialPickup = shipment.residential_pickup,
                    ResidentialDelivery = shipment.residential_delivery,
                    InsidePickup = shipment.inside_pickup,
                    InsideDelivery = shipment.inside_delivery,
                    SortAndSegregate = shipment.sort_and_segregate,
                    StopoffCharge = shipment.stopoff_charge
                });

                using (SqlConnection conn = new SqlConnection(Configuration.FreightEstimatorSqlConnection))
                {
                    conn.Open();
                    int consumerId;
                    using (SqlCommand find = new SqlCommand("SELECT ConsumerId FROM dbo.Consumer WHERE Name = @n AND IsActive = 1", conn))
                    {
                        find.Parameters.Add("@n", SqlDbType.VarChar, 100).Value = PlantPageConsumerName;
                        object id = find.ExecuteScalar();
                        if (id == null) return false;
                        consumerId = (int)id;
                    }
                    using (SqlCommand cmd = new SqlCommand("LogQuote", conn) { CommandType = CommandType.StoredProcedure })
                    {
                        cmd.Parameters.Add("@QuoteId", SqlDbType.UniqueIdentifier).Value = shipment.QuoteId;
                        cmd.Parameters.Add("@ConsumerId", SqlDbType.Int).Value = consumerId;
                        cmd.Parameters.Add("@ReferenceNumber", SqlDbType.VarChar, 100).Value = shipment.QuoteId.ToString();
                        cmd.Parameters.Add("@PlantCode", SqlDbType.VarChar, 10).Value = (object)shipment.PlantId ?? string.Empty;
                        cmd.Parameters.Add("@RequestJson", SqlDbType.NVarChar, -1).Value = requestJson;
                        cmd.ExecuteNonQuery();
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
