
using System.Net.Http.Json;
using System.Text.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerRegisterPage : ContentPage
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    public SellerRegisterPage()
    {
        InitializeComponent();
    }

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        if (!RegisterButton.IsEnabled)
            return;

        string fullName = FullNameEntry.Text?.Trim() ?? "";
        string businessName = BusinessNameEntry.Text?.Trim() ?? "";
        string email = EmailEntry.Text?.Trim() ?? "";
        string phone = PhoneEntry.Text?.Trim() ?? "";
        string password = PasswordEntry.Text ?? "";
        string confirmPassword = ConfirmPasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(businessName) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(phone) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(confirmPassword))
        {
            await DisplayAlertAsync("Missing Information",
                "Please complete all fields.", "OK");
            return;
        }

        if (!email.Contains('@') || !email.Contains('.'))
        {
            await DisplayAlertAsync("Invalid Email",
                "Please enter a valid email address.", "OK");
            return;
        }

        if (password.Length < 8)
        {
            await DisplayAlertAsync("Weak Password",
                "Your password must contain at least 8 characters.", "OK");
            return;
        }

        if (password != confirmPassword)
        {
            await DisplayAlertAsync("Password Mismatch",
                "Your passwords do not match.", "OK");
            return;
        }

        try
        {
            RegisterButton.IsEnabled = false;
            RegisterButton.Text = "Checking Server...";

            // TEST 1: Check connection from the MAUI app
            Console.WriteLine("Testing FishGo API connection...");

            var healthResponse = await httpClient.GetAsync("health");

            if (!healthResponse.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"API health check failed: {healthResponse.StatusCode}");
            }

            Console.WriteLine("API connection successful!");

            // TEST 2: Submit seller registration
            RegisterButton.Text = "Creating Account...";

            var registrationData = new
            {
                FullName = fullName,
                BusinessName = businessName,
                Email = email,
                Phone = phone,
                Password = password
            };

            Console.WriteLine("Sending seller registration request...");

            var response = await httpClient.PostAsJsonAsync(
                "api/sellers/register",
                registrationData);

            string responseBody =
                await response.Content.ReadAsStringAsync();

            Console.WriteLine($"Registration response: {(int)response.StatusCode}");
            Console.WriteLine(responseBody);

            if (response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Registration Successful",
                    "Your seller account has been created successfully! Your account is pending approval.",
                    "OK");

                await Shell.Current.GoToAsync("//seller-login");
            }
            else
            {
                string errorMessage = "Registration failed. Please try again.";

                try
                {
                    using var document = JsonDocument.Parse(responseBody);

                    if (document.RootElement.TryGetProperty(
                        "message", out var message))
                    {
                        errorMessage = message.GetString() ?? errorMessage;
                    }
                }
                catch (JsonException)
                {
                    // Keep default error message.
                }

                await DisplayAlertAsync(
                    "Registration Failed",
                    errorMessage,
                    "OK");
            }
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Request Timeout",
                "The FishGo API did not respond within 30 seconds. Check the API terminal.",
                "OK");
        }
        catch (HttpRequestException ex)
        {
            await DisplayAlertAsync(
                "Connection Error",
                ex.Message,
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error",
                ex.Message,
                "OK");
        }
        finally
        {
            RegisterButton.IsEnabled = true;
            RegisterButton.Text = "Create Seller Account";
        }
    }

    private async void OnBackToLoginClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//seller-login");
    }
}
