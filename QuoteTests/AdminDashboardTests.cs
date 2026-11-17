namespace FreightEstimator.QuoteTests
{
    /// <summary>The admin dashboard area: every page sits behind the same allow-list as the Poller Monitor (ADR 0006) and shares the left-nav layout.</summary>
    public class AdminDashboardTests
    {
        private const string Allowed = "WBF\\pmenefee";

        [TearDown]
        public void TearDown() => AuthenticationServer.Models.Configuration.ConnectionStringSource = null;   // as AdminHostTests: the app sets it at startup

        [TestCase("/Admin")]
        [TestCase("/Admin/Quotes")]
        [TestCase("/Admin/Users")]
        [TestCase("/Admin/Settings")]
        public async Task AnAllowedUserOpensEveryPageInTheAreaWithTheLeftNav(string path)
        {
            using var app = AdminHostTests.App("Production", Allowed);

            HttpResponseMessage response = await AdminHostTests.ClientFor(app, Allowed).GetAsync(path);
            string html = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK));
            Assert.That(html, Does.Contain("admin-side"));
            Assert.That(html, Does.Contain("/Admin/PollerMonitor"));
        }

        [TestCase("/Admin")]
        [TestCase("/Admin/Quotes")]
        [TestCase("/Admin/Users")]
        [TestCase("/Admin/Settings")]
        public async Task SomeoneNotListedGetsA403OnEveryPageInTheArea(string path)
        {
            using var app = AdminHostTests.App("Production", Allowed);

            HttpResponseMessage response = await AdminHostTests.ClientFor(app, "WBF\\someoneelse").GetAsync(path);

            Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
        }

        [Test]
        public async Task TheDashboardSaysItsFiguresAreStandIns()
        {
            using var app = AdminHostTests.App("Production", Allowed);

            string html = await (await AdminHostTests.ClientFor(app, Allowed).GetAsync("/Admin")).Content.ReadAsStringAsync();

            Assert.That(html, Does.Contain("STAND-IN DATA"));
        }

        [Test]
        public async Task TheUsersPageListsTheConfiguredAdmins()
        {
            using var app = AdminHostTests.App("Production", Allowed, "WBF\\jdoe");

            string html = await (await AdminHostTests.ClientFor(app, Allowed).GetAsync("/Admin/Users")).Content.ReadAsStringAsync();

            Assert.That(html, Does.Contain("WBF\\pmenefee"));
            Assert.That(html, Does.Contain("WBF\\jdoe"));
        }
    }
}
