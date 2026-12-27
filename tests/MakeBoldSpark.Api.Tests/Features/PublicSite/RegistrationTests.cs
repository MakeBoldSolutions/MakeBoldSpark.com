using System.Net;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace MakeBoldSpark.Api.Tests.Features.PublicSite;

[TestClass]
public sealed class RegistrationTests
{
    [TestMethod]
    public async Task Registration_IsClosedByDefault_AndSignInStillWorks()
    {
        await using var factory = new MakeBoldSparkWebApplicationFactory();
        await factory.InitializeAsync();
        using var client = factory.CreateClient();

        // A real token, so that the request is refused for the right reason.
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var token = Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.AreNotEqual("", token);

        foreach (var page in new[] { "Register", "RegisterConfirmation?email=a@example.com", "ExternalLogin" })
        {
            using var get = await client.GetAsync("/Identity/Account/" + page);
            using var post = await client.PostAsync("/Identity/Account/" + page, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Input.Email"] = "spam@example.com",
                ["Input.Password"] = "Spam-1234!",
                ["Input.ConfirmPassword"] = "Spam-1234!",
            }));
            Assert.AreEqual(HttpStatusCode.NotFound, get.StatusCode, page);
            Assert.AreEqual(HttpStatusCode.NotFound, post.StatusCode, $"POST {page}");
        }
    }

    [TestMethod]
    public async Task Registration_OpensWithTheSetting()
    {
        await using var factory = new MakeBoldSparkWebApplicationFactory();
        await factory.InitializeAsync();
        await using var open = factory.WithWebHostBuilder(builder => builder.UseSetting("WebSpark:AllowRegistration", "true"));
        using var client = open.CreateClient();

        using var response = await client.GetAsync("/Identity/Account/Register");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
