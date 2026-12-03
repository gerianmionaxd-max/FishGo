
using System.Net.Http.Json;
using System.Text.Json;
using MobileApp.Controls;
using MobileApp.Pages.Buyer;
using MobileApp.Pages.Seller;

namespace MobileApp.Pages.Auth;

/// <summary>
/// One screen, four flows: buyer sign-in, buyer sign-up, seller sign-in and
/// seller sign-up. It replaces the old "Choose Role" page plus the two separate
/// login pages, and talks to the same four existing API endpoints.
/// </summary>
public partial class AuthPage : ContentPage
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private bool isRegisterMode;
    private bool isSellerRole;
    private bool isBusy;
    private bool isPasswordVisible;

    public AuthPage()
    {
        InitializeComponent();

        // Enter on the password field submits.
        PasswordEntry.Completed += async (_, _) => await SubmitAsync();

        ApplyMode();
    }

    // ==========================================
    // MODE / ROLE SWITCHING
    // ==========================================

    private void OnModeTapped(object? sender, TappedEventArgs e)
    {
        // NB: in MAUI the Tapped sender is the *view*, not the recogniser, so the
        // payload arrives on TappedEventArgs.Parameter (the CommandParameter).
        string? mode = e.Parameter as string;
        isRegisterMode = string.Equals(mode, "register", StringComparison.OrdinalIgnoreCase);
        ApplyMode();
    }

    private void OnRoleTapped(object? sender, TappedEventArgs e)
    {
        string? role = e.Parameter as string;
        isSellerRole = string.Equals(role, "seller", StringComparison.OrdinalIgnoreCase);
        ApplyMode();
    }

    private void ApplyMode()
    {
        ClearError();

        // --- Segmented mode control ---
        SetSegment(LoginTabBorder, LoginTabLabel, selected: !isRegisterMode);
        SetSegment(RegisterTabBorder, RegisterTabLabel, selected: isRegisterMode);

        // --- Role cards ---
        BuyerRoleBorder.Stroke = isSellerRole ? Theme.Line : Theme.Navy;
        BuyerRoleBorder.StrokeThickness = isSellerRole ? 1 : 1.5;
        BuyerRoleLabel.TextColor = isSellerRole ? Theme.InkMuted : Theme.Ink;
        BuyerRoleLabel.FontFamily = isSellerRole ? "OpenSansRegular" : "OpenSansSemibold";
        BuyerRoleIcon.Source = ImageSource.FromFile(
            isSellerRole ? "ic_basket_muted.png" : "ic_basket_teal.png");

        SellerRoleBorder.Stroke = isSellerRole ? Theme.Navy : Theme.Line;
        SellerRoleBorder.StrokeThickness = isSellerRole ? 1.5 : 1;
        SellerRoleLabel.TextColor = isSellerRole ? Theme.Ink : Theme.InkMuted;
        SellerRoleLabel.FontFamily = isSellerRole ? "OpenSansSemibold" : "OpenSansRegular";
        SellerRoleIcon.Source = ImageSource.FromFile(
            isSellerRole ? "ic_store_teal.png" : "ic_store_muted.png");

        // --- Which fields are needed ---
        RegisterFieldsLayout.IsVisible = isRegisterMode;
        BusinessNameBlock.IsVisible = isRegisterMode && isSellerRole;
        ConfirmPasswordBlock.IsVisible = isRegisterMode;
        PasswordHintLabel.IsVisible = isRegisterMode;
        FullNameEntry.Placeholder = isSellerRole
            ? "Name of the store owner"
            : "Juan Dela Cruz";

        // --- Copy ---
        FormTitleLabel.Text = isRegisterMode
            ? (isSellerRole ? "Open your store" : "Join FishGo")
            : "Welcome back";

        FormSubtitleLabel.Text = isRegisterMode
            ? (isSellerRole
                ? "List your haul and reach buyers across General Santos."
                : "Create an account to order today's freshest seafood.")
            : (isSellerRole
                ? "Sign in to manage your listings and orders."
                : "Sign in to keep browsing today's catch.");

        SubmitButton.Text = isRegisterMode
            ? (isSellerRole ? "Create seller account" : "Create account")
            : "Sign in";

        FinePrintLabel.Text = isRegisterMode
            ? (isSellerRole
                ? "Your store goes live as soon as your first listing is published."
                : "Track orders, save favourites and reorder the catch you love.")
            : (isSellerRole
                ? "Sign in with the email and password you registered your store with."
                : "Sign in with the email you used to order. Passwords are never stored on this device.");

        SubmitButton.IsEnabled = !isBusy;
    }

    private static void SetSegment(Border border, Label label, bool selected)
    {
        border.BackgroundColor = selected ? Theme.Surface : Colors.Transparent;
        label.TextColor = selected ? Theme.Ink : Theme.InkMuted;
        label.FontFamily = selected ? "OpenSansSemibold" : "OpenSansRegular";
        // The selected segment gets a whisper of a shadow; the other one gets a
        // zero-opacity shadow rather than null, because VisualElement.Shadow is
        // non-nullable under this project's nullable settings.
        border.Shadow = selected
            ? new Shadow { Brush = new SolidColorBrush(Theme.Ink), Offset = new Point(0, 1), Radius = 4, Opacity = 0.08f }
            : new Shadow { Brush = new SolidColorBrush(Colors.Transparent), Offset = new Point(0, 0), Radius = 0, Opacity = 0 };
    }

    // ==========================================
    // PASSWORD REVEAL
    // ==========================================

    private void OnRevealPasswordClicked(object? sender, EventArgs e)
    {
        isPasswordVisible = !isPasswordVisible;
        PasswordEntry.IsPassword = !isPasswordVisible;
        PasswordRevealButton.Source = ImageSource.FromFile(
            isPasswordVisible ? "ic_eye_off_muted.png" : "ic_eye_muted.png");
    }

    // ==========================================
    // SUBMIT
    // ==========================================

    private async void OnSubmitClicked(object? sender, EventArgs e)
    {
        await SubmitAsync();
    }

    private async Task SubmitAsync()
    {
        if (isBusy)
        {
            return;
        }

        ClearError();

        string email = (EmailEntry.Text ?? string.Empty).Trim();
        string password = PasswordEntry.Text ?? string.Empty;
        string fullName = (FullNameEntry.Text ?? string.Empty).Trim();
        string phone = (PhoneEntry.Text ?? string.Empty).Trim();
        string businessName = (BusinessNameEntry.Text ?? string.Empty).Trim();

        // --- Local validation, shown inline instead of in a popup ---
        if (email.Length == 0 || !email.Contains('@') || email.EndsWith('@'))
        {
            ShowError("Enter a valid email address so we can reach you.");
            return;
        }

        if (isRegisterMode && password.Length < 8)
        {
            ShowError("Choose a password with at least 8 characters.");
            return;
        }

        if (isRegisterMode && !string.Equals(password, ConfirmPasswordEntry.Text ?? string.Empty, StringComparison.Ordinal))
        {
            ShowError("Those passwords do not match. Please retype them.");
            return;
        }

        if (!isRegisterMode && password.Length == 0)
        {
            ShowError("Enter your password to continue.");
            return;
        }

        if (isRegisterMode && fullName.Length < 2)
        {
            ShowError("Please enter your full name.");
            return;
        }

        if (isRegisterMode && phone.Length < 7)
        {
            ShowError("Please enter a reachable mobile number.");
            return;
        }

        if (isRegisterMode && isSellerRole && businessName.Length < 2)
        {
            ShowError("Give your store a name buyers will recognise.");
            return;
        }

        SetBusy(true);

        try
        {
            if (isRegisterMode)
            {
                string? error = await RegisterAsync(email, password, fullName, phone, businessName);

                if (error != null)
                {
                    ShowError(error);
                    return;
                }

                // Registration succeeded - sign the new account straight in.
                string? loginError = await SignInAsync(email, password);

                if (loginError != null)
                {
                    ShowError(loginError);
                    // Fall back to sign-in mode so the user is not stranded.
                    isRegisterMode = false;
                    ApplyMode();
                }

                return;
            }

            string? message = await SignInAsync(email, password);

            if (message != null)
            {
                ShowError(message);
            }
        }
        catch (TaskCanceledException)
        {
            ShowError("The FishGo server took too long to respond. Please try again.");
        }
        catch (HttpRequestException)
        {
            ShowError("Cannot reach the FishGo server. Check that the API is running, then retry.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Returns null on success, otherwise a human-readable message.</summary>
    private async Task<string?> RegisterAsync(
        string email, string password, string fullName, string phone, string businessName)
    {
        object payload = isSellerRole
            ? new { FullName = fullName, BusinessName = businessName, Email = email, Phone = phone, Password = password }
            : new { FullName = fullName, Email = email, Phone = phone, Password = password };

        string endpoint = isSellerRole ? "api/sellers/register" : "api/buyers/register";

        using var response = await Http.PostAsJsonAsync(endpoint, payload);
        string body = await response.Content.ReadAsStringAsync();

        if (response.IsSuccessStatusCode)
        {
            return null;
        }

        return ExtractMessage(body)
            ?? (response.StatusCode switch
            {
                System.Net.HttpStatusCode.Conflict => "That email is already registered. Try signing in instead.",
                _ => "We could not create your account. Please review your details."
            });
    }

    /// <summary>Returns null on success, otherwise a human-readable message.</summary>
    private async Task<string?> SignInAsync(string email, string password)
    {
        string endpoint = isSellerRole ? "api/sellers/login" : "api/buyers/login";

        using var response = await Http.PostAsJsonAsync(
            endpoint, new { Email = email, Password = password });

        string body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                return isSellerRole
                    ? "No store matches that email and password. Check your details or create a seller account."
                    : "That email and password do not match. Check your details or create an account.";
            }

            return ExtractMessage(body) ?? "Sign in failed. Please try again.";
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        string id = root.TryGetProperty("id", out var idElement)
            ? idElement.GetString() ?? string.Empty
            : string.Empty;

        string name = root.TryGetProperty("fullName", out var nameElement)
            ? nameElement.GetString() ?? string.Empty
            : string.Empty;

        if (string.IsNullOrWhiteSpace(id))
        {
            return "The server returned an incomplete account. Please try again.";
        }

        if (isSellerRole)
        {
            string business = root.TryGetProperty("businessName", out var businessElement)
                ? businessElement.GetString() ?? "My Seafood Store"
                : "My Seafood Store";

            await Shell.Current.GoToAsync(
                nameof(SellerDashboardPage),
                new Dictionary<string, object>
                {
                    ["SellerId"] = id,
                    ["FullName"] = string.IsNullOrWhiteSpace(name) ? "Seller" : name,
                    ["BusinessName"] = business
                });

            return null;
        }

        BuyerSession.BuyerId = id;
        BuyerSession.FullName = string.IsNullOrWhiteSpace(name) ? "Buyer" : name;
        BuyerSession.Email = root.TryGetProperty("email", out var emailElement)
            ? emailElement.GetString() ?? email
            : email;
        // Sign-in body carries the phone number the account was registered with.
        BuyerSession.Phone = root.TryGetProperty("phone", out var phoneElement)
            ? phoneElement.GetString() ?? string.Empty
            : string.Empty;
        BuyerSession.ProfileImageUrl = root.TryGetProperty("profileImageUrl", out var photoElement)
            ? photoElement.GetString()
            : null;

        await Shell.Current.GoToAsync(nameof(BuyerHomePage));
        return null;
    }

    private static string? ExtractMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);

            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("message", out var message))
            {
                string? text = message.GetString();

                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }
        catch (JsonException)
        {
            // Body was not JSON; fall through to the generic message.
        }

        return null;
    }

    // ==========================================
    // UI STATE
    // ==========================================

    private void SetBusy(bool busy)
    {
        isBusy = busy;

        SubmitButton.IsEnabled = !busy;
        BusyIndicator.IsVisible = busy;
        BusyIndicator.IsRunning = busy;

        if (busy)
        {
            SubmitButton.Text = isRegisterMode ? "Creating account…" : "Signing in…";
        }
        else
        {
            SubmitButton.Text = isRegisterMode
                ? (isSellerRole ? "Create seller account" : "Create account")
                : "Sign in";
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorBanner.IsVisible = true;
    }

    private void ClearError()
    {
        ErrorBanner.IsVisible = false;
        ErrorLabel.Text = string.Empty;
    }
}
