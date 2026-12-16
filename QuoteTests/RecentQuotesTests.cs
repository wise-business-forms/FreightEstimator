using AuthenticationServer.Models.Services;

namespace FreightEstimator.QuoteTests
{
    /// <summary>
    /// Recent Quotes (dev-only Plant page panel): a logged Quote's request JSON, whichever Consumer wrote it, is turned into
    /// the Plant page's form fields. Pure parsing, no database.
    /// </summary>
    public class RecentQuotesTests
    {
        [Test]
        public void AWafeQuoteMapsEveryLoggedField()
        {
            string json = "{\"PlantId\":\"ALP\",\"Address\":\"1 Main St\",\"City\":\"Anytown\",\"State\":\"PA\",\"Zip\":\"15201\",\"Country\":\"United States\"," +
                "\"Packages\":3,\"PackageWeight\":10.0,\"LastPackageWeight\":4.0,\"AcctNum\":\"123\",\"DeliverySignatureRequired\":\"Yes\"," +
                "\"IncludeGroundFreight\":\"Yes\",\"IncludeLtl\":\"Yes\",\"FreightClass\":70,\"PickupDate\":\"2030-01-02\",\"LiftgateDelivery\":true,\"StopoffCharge\":true}";

            RecentQuote q = RecentQuotes.Parse("WAFE", json);

            Assert.That(q.Mappable, Is.True);
            Assert.That(q.Fields["Address"], Is.EqualTo("1 Main St"));
            Assert.That(q.Fields["City"], Is.EqualTo("Anytown"));
            Assert.That(q.Fields["State_selection"], Is.EqualTo("PA"));
            Assert.That(q.Fields["Zip"], Is.EqualTo("15201"));
            Assert.That(q.Fields["Country_selection"], Is.EqualTo("United States"));
            Assert.That(q.Fields["number_of_packages"], Is.EqualTo("3"));
            Assert.That(q.Fields["package_weight"], Is.EqualTo("10"));
            Assert.That(q.Fields["last_package_weight"], Is.EqualTo("4"));
            Assert.That(q.Fields["AcctNum"], Is.EqualTo("123"));
            Assert.That(q.Fields["delivery_signature_required_selection"], Is.EqualTo("Yes"));
            Assert.That(q.Fields["include_ground_rate_selection"], Is.EqualTo("Yes"));
            Assert.That(q.Fields["include_ltl_rate_selection"], Is.EqualTo("Yes"));
            Assert.That(q.Fields["freight_class_selected"], Is.EqualTo("70"));
            Assert.That(q.Fields["pick_up_date"], Is.EqualTo("2030-01-02"));
            Assert.That(q.Fields["liftgate_delivery"], Is.EqualTo("true"));
            Assert.That(q.Fields["stopoff_charge"], Is.EqualTo("true"));
            Assert.That(q.Fields.ContainsKey("inside_pickup"), Is.False, "an accessorial that was not set is left alone");
        }

        [Test]
        public void AnOldWafeQuoteWithoutTheNewFieldsStillMapsWhatItHas()
        {
            string json = "{\"PlantId\":\"ALP\",\"Address\":\"1 Main St\",\"City\":\"Anytown\",\"State\":\"PA\",\"Zip\":\"15201\",\"Country\":\"United States\",\"Packages\":2,\"PackageWeight\":10.0,\"LastPackageWeight\":0.0,\"UserName\":\"TBD\"}";

            RecentQuote q = RecentQuotes.Parse("WAFE", json);

            Assert.That(q.Mappable, Is.True);
            Assert.That(q.Fields["number_of_packages"], Is.EqualTo("2"));
            Assert.That(q.Fields.ContainsKey("AcctNum"), Is.False);
            Assert.That(q.Fields.ContainsKey("pick_up_date"), Is.False);
        }

        [Test]
        public void AnApiQuoteMapsItsDestinationAndPackages()
        {
            string json = "{\"plantCode\":\"ALP\",\"referenceNumber\":\"R1\",\"destination\":{\"address\":\"2 Oak Ave\",\"city\":\"Troy\",\"state\":\"NY\",\"postalCode\":\"12180\",\"country\":\"US\"}," +
                "\"packages\":[{\"weight\":10},{\"weight\":10},{\"weight\":7.5}],\"freightClass\":85}";

            RecentQuote q = RecentQuotes.Parse("Acme", json);

            Assert.That(q.Mappable, Is.True);
            Assert.That(q.Fields["Address"], Is.EqualTo("2 Oak Ave"));
            Assert.That(q.Fields["Zip"], Is.EqualTo("12180"));
            Assert.That(q.Fields["number_of_packages"], Is.EqualTo("3"));
            Assert.That(q.Fields["package_weight"], Is.EqualTo("10"));
            Assert.That(q.Fields["last_package_weight"], Is.EqualTo("7.5"));
            Assert.That(q.Fields["freight_class_selected"], Is.EqualTo("85"));
            Assert.That(q.Fields.ContainsKey("Country_selection"), Is.False, "the API says US, the form says United States: left at its default");
        }

        [Test]
        public void AnApiQuoteWhosePackagesAllDifferCannotBeMapped()
        {
            string json = "{\"plantCode\":\"ALP\",\"destination\":{\"address\":\"2 Oak Ave\",\"city\":\"Troy\",\"state\":\"NY\",\"postalCode\":\"12180\"},\"packages\":[{\"weight\":10},{\"weight\":12},{\"weight\":7}]}";

            Assert.That(RecentQuotes.Parse("Acme", json).Mappable, Is.False);
        }

        [Test]
        public void ACostPlusQuoteMapsItsRequestColumns()
        {
            string json = "{\"LoginId\":\"u\",\"QtyNumber\":1,\"ToAddress\":\"3 Elm\",\"ToCity\":\"Reno\",\"ToState\":\"NV\",\"ToZip\":\"89501\",\"ToCountry\":\"US\",\"FromState\":\"PA\",\"NumPackages\":4,\"PkgWeight\":12,\"LastPkgWeight\":5}";

            RecentQuote q = RecentQuotes.Parse("CostPlus", json);

            Assert.That(q.Mappable, Is.True);
            Assert.That(q.Fields["Address"], Is.EqualTo("3 Elm"));
            Assert.That(q.Fields["State_selection"], Is.EqualTo("NV"));
            Assert.That(q.Fields["number_of_packages"], Is.EqualTo("4"));
            Assert.That(q.Fields["last_package_weight"], Is.EqualTo("5"));
        }

        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase("[1,2]")]
        public void AnUnreadableRequestIsListedButNotMappable(string json)
        {
            RecentQuote q = RecentQuotes.Parse("WAFE", json);

            Assert.That(q.Mappable, Is.False);
            Assert.That(q.Fields, Is.Empty);
        }

        [Test]
        public void ThePickupDateIsOnlyKeptWhenItIsTodayOrLater()
        {
            DateTime today = new DateTime(2026, 12, 16);

            Assert.That(RecentQuotes.UsablePickupDate("2026-12-15", today), Is.Null);
            Assert.That(RecentQuotes.UsablePickupDate("2026-12-16", today), Is.EqualTo("2026-12-16"));
            Assert.That(RecentQuotes.UsablePickupDate("2027-01-03", today), Is.EqualTo("2027-01-03"));
            Assert.That(RecentQuotes.UsablePickupDate("garbage", today), Is.Null);
        }
    }
}
