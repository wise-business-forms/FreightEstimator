using System.Configuration;
using System.Data.SqlClient;
using AuthenticationServer.Models;
using AuthenticationServer.Models.Services;

namespace FreightEstimator.QuoteTests
{
    /// <summary>
    /// A Plant page (WAFE) quote is tracked as a dbo.Quote row under the "WAFE" Consumer, with the Quote ID's text as its
    /// Reference Number. Runs against the FreightEstimator test database only (SandboxGuard). Removes its Quote, and the
    /// WAFE Consumer if this test had to add it.
    /// </summary>
    public class PlantPageQuoteLogTests
    {
        private bool _addedConsumer;
        private Guid _quoteId;

        private static SqlConnection Open()
        {
            var conn = new SqlConnection(ConfigurationManager.ConnectionStrings["FreightEstimator"].ConnectionString);
            conn.Open();
            return conn;
        }

        [SetUp]
        public void SetUp()
        {
            SandboxGuard.Require();
            using (var conn = Open())
            using (var cmd = new SqlCommand(
                "IF NOT EXISTS (SELECT 1 FROM dbo.Consumer WHERE Name = 'WAFE') BEGIN " +
                "INSERT dbo.Consumer (Name, ApiKeyHash) VALUES ('WAFE', HASHBYTES('SHA2_256', CONVERT(VARCHAR(36), NEWID()))); SELECT 1 END ELSE SELECT 0", conn))
                _addedConsumer = (int)cmd.ExecuteScalar() == 1;
        }

        [TearDown]
        public void TearDown()
        {
            using (var conn = Open())
            {
                using (var cmd = new SqlCommand("DELETE dbo.Quote WHERE QuoteId = @q", conn))
                {
                    cmd.Parameters.AddWithValue("@q", _quoteId);
                    cmd.ExecuteNonQuery();
                }
                if (_addedConsumer)
                    using (var cmd = new SqlCommand("DELETE dbo.Consumer WHERE Name = 'WAFE'", conn))
                        cmd.ExecuteNonQuery();
            }
        }

        [Test]
        public void APlantPageQuoteIsRecordedUnderTheWafeConsumer()
        {
            _quoteId = Guid.NewGuid();
            var shipment = new Shipment { QuoteId = _quoteId, PlantId = "ALP", Address = "1 Main St", City = "Anytown", State_selection = "PA", Zip = "15201", number_of_packages = 2, package_weight = 10 };

            Assert.That(QuoteLog.RecordPlantPage(shipment), Is.True);

            using (var conn = Open())
            using (var cmd = new SqlCommand(
                "SELECT c.Name, q.ReferenceNumber, q.PlantCode FROM dbo.Quote q JOIN dbo.Consumer c ON c.ConsumerId = q.ConsumerId WHERE q.QuoteId = @q", conn))
            {
                cmd.Parameters.AddWithValue("@q", _quoteId);
                using (var r = cmd.ExecuteReader())
                {
                    Assert.That(r.Read(), Is.True, "no Quote row was written");
                    Assert.That(r.GetString(0), Is.EqualTo("WAFE"));
                    Assert.That(r.GetString(1), Is.EqualTo(_quoteId.ToString()));
                    Assert.That(r.GetString(2), Is.EqualTo("ALP"));
                }
            }
        }

        [Test]
        public void TheWholeFormIsLoggedSoARecentQuoteCanFillItBackIn()
        {
            _quoteId = Guid.NewGuid();
            var shipment = new Shipment
            {
                QuoteId = _quoteId, PlantId = "ALP", Address = "1 Main St", City = "Anytown", State_selection = "PA", Zip = "15201",
                number_of_packages = 3, package_weight = 10, last_package_weight = 4, AcctNum = "123",
                include_ltl_rate_selection = "Yes", freight_class_selected = 70, pick_up_date = DateTime.Today.AddDays(2),
                liftgate_delivery = true
            };
            Assert.That(QuoteLog.RecordPlantPage(shipment), Is.True);

            RecentQuote quote = RecentQuotes.ForPlant("ALP", 200).Single(q => q.QuoteId == _quoteId);

            Assert.That(quote.Consumer, Is.EqualTo("WAFE"));
            Assert.That(quote.Mappable, Is.True);
            Assert.That(quote.Fields["AcctNum"], Is.EqualTo("123"));
            Assert.That(quote.Fields["include_ltl_rate_selection"], Is.EqualTo("Yes"));
            Assert.That(quote.Fields["freight_class_selected"], Is.EqualTo("70"));
            Assert.That(quote.Fields["liftgate_delivery"], Is.EqualTo("true"));
            Assert.That(quote.Fields["pick_up_date"], Is.EqualTo(DateTime.Today.AddDays(2).ToString("yyyy-MM-dd")));
            Assert.That(quote.Fields["last_package_weight"], Is.EqualTo("4"));
        }
    }
}
