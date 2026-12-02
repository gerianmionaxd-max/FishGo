
using System.Net.Http.Json;
using System.Text.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerLoginPage : ContentPage
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    public SellerLoginPage()
    {
        InitializeComponent();
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        string email = EmailEntry.Text?.Trim() ?? "";
        string password = PasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            await DisplayAlertAsync(
                "Missing Information",
                "Please enter your email and password.",
                "OK");
            return;
        }

        try
        {
            if (sender is Button button)
            {
                button.IsEnabled = false;
                button.Text = "Logging in...";
            }

            var loginData = new
            {
                Email = email,
                Password = password
            };

            var response = await httpClient.PostAsJsonAsync(
                "api/sellers/login", loginData);

            string responseBody =
                await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(responseBody);

                string sellerId = document.RootElement
                    .GetProperty("id").GetString() ?? "";

                string fullName = document.RootElement
                    .GetProperty("fullName").GetString() ?? "Seller";

                string businessName = document.RootElement
                    .GetProperty("businessName").GetString()
                    ?? "My Seafood Store";

                await Shell.Current.GoToAsync(
                    nameof(SellerDashboardPage),
                    new Dictionary<string, object>
                    {
                        ["SellerId"] = sellerId,
                        ["FullName"] = fullName,
                        ["BusinessName"] = businessName
                    });
            }
            else
            {
                string errorMessage = "Invalid email or password.";

                try
                {
                    using var document = JsonDocument.Parse(responseBody);

                    if (document.RootElement.TryGetProperty(
                        "message", out var message))
                    {
                        errorMessage =
                            message.GetString() ?? errorMessage;
                    }
                }
                catch (JsonException) { }

                await DisplayAlertAsync(
                    "Login Failed", errorMessage, "OK");
            }
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Request Timeout",
                "The FishGo server took too long to respond.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to the FishGo API. Check that the server is running.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
        finally
        {
            if (sender is Button loginButton)
            {
                loginButton.IsEnabled = true;
                loginButton.Text = "Sign In";
            }
        }
    }

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(SellerRegisterPage));
    }
}
