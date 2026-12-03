
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls.Shapes;
using MobileApp.Controls;

namespace MobileApp.Pages.Buyer;

/// <summary>
/// Manual GCash settlement: show where to send the money, take the reference
/// (and an optional screenshot), and hand it to the seller for verification.
/// Reached straight after checkout, or from the Pay now button on an order.
/// </summary>
public class BuyerPaymentPage : ContentPage, IQueryAttributable
{
    private readonly Label amountLabel;
    private readonly Label payeeNumberLabel;
    private readonly Label payeeNameLabel;
    private readonly Label statusLabel;
    private readonly Label referenceHintLabel;
    private readonly Entry referenceEntry;
    private readonly Button chooseScreenshotButton;
    private readonly Button submitButton;
    private readonly Image screenshotPreview;
    private readonly ContentView formHost;
    private readonly ActivityIndicator spinner;

    private BuyerOrder? order;
    private string orderId = "";
    private byte[]? screenshotBytes;
    private string screenshotFileName = "gcash.jpg";
    private bool isBusy;

    public BuyerPaymentPage()
    {
        Title = "Pay with GCash";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        amountLabel = new Label
        {
            Text = "₱0.00",
            FontSize = 30,
            CharacterSpacing = -0.6,
            FontFamily = "OpenSansSemibold",
            TextColor = Colors.White
        };

        payeeNumberLabel = new Label
        {
            Text = "—",
            FontSize = 20,
            CharacterSpacing = 0.5,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink
        };

        payeeNameLabel = new Label
        {
            Text = "",
            FontSize = 12.5,
            TextColor = Theme.InkMuted
        };

        referenceEntry = new Entry
        {
            Placeholder = "e.g. 0246 1234 5678",
            PlaceholderColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 15,
            BackgroundColor = Colors.Transparent
        };

        referenceHintLabel = new Label
        {
            Text = "Find the reference number on your GCash receipt after sending.",
            FontSize = 11.5,
            LineHeight = 1.35,
            TextColor = Theme.InkMuted
        };

        screenshotPreview = new Image
        {
            IsVisible = false,
            HeightRequest = 170,
            Aspect = Aspect.AspectFill
        };

        chooseScreenshotButton = new Button
        {
            Text = "Attach screenshot (optional)",
            Style = (Style)Application.Current!.Resources["GhostButton"],
            HeightRequest = 44,
            FontSize = 13
        };
        chooseScreenshotButton.Clicked += OnChooseScreenshotClicked;

        submitButton = new Button
        {
            Text = "I have sent the payment",
            Style = (Style)Application.Current!.Resources["AccentButton"]
        };
        submitButton.Clicked += OnSubmitClicked;

        statusLabel = new Label
        {
            IsVisible = false,
            FontSize = 12.5,
            LineHeight = 1.35,
            TextColor = Theme.Danger
        };

        spinner = new ActivityIndicator
        {
            IsVisible = false,
            IsRunning = false,
            Color = Theme.Accent,
            HorizontalOptions = LayoutOptions.Center
        };

        // ---------- Amount hero ----------
        var hero = new Border
        {
            BackgroundColor = Theme.Navy,
            StrokeThickness = 0,
            Padding = new Thickness(18),
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label
                    {
                        Text = "AMOUNT TO SEND",
                        FontSize = 10.5,
                        CharacterSpacing = 1.4,
                        FontFamily = "OpenSansSemibold",
                        TextColor = Color.FromArgb("#9FC3CD")
                    },
                    amountLabel
                }
            }
        };

        // ---------- Payee ----------
        var copyButton = new Button
        {
            Text = "Copy",
            Style = (Style)Application.Current!.Resources["SmallButton"],
            VerticalOptions = LayoutOptions.Center
        };
        copyButton.Clicked += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(payeeNumberLabel.Text) || payeeNumberLabel.Text == "—")
            {
                return;
            }

            await Clipboard.Default.SetTextAsync(payeeNumberLabel.Text);
            Status("GCash number copied.", Theme.Success);
        };

        var payeeGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };
        payeeGrid.Add(new VerticalStackLayout
        {
            Spacing = 3,
            Children = { payeeNumberLabel, payeeNameLabel }
        }, 0, 0);
        payeeGrid.Add(copyButton, 1, 0);

        var payeeCard = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    BuyerChrome.Micro("SEND TO THIS GCASH NUMBER", Theme.Accent),
                    payeeGrid
                }
            }
        };

        // ---------- Steps ----------
        var stepsCard = new Border
        {
            BackgroundColor = Theme.SurfaceMuted,
            StrokeThickness = 0,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    Step("1", "Open GCash and choose Send Money → Express Send."),
                    Step("2", "Enter the number above, then the exact amount."),
                    Step("3", "Send it, then copy the reference number from the receipt."),
                    Step("4", "Paste the reference here and tap the button below.")
                }
            }
        };

        // ---------- Reference + screenshot ----------
        var form = new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 4,
                    Children =
                    {
                        BuyerChrome.Micro("GCASH REFERENCE NUMBER", Theme.InkMuted),
                        BuyerChrome.Field(referenceEntry, AppIcons.Wallet),
                        referenceHintLabel
                    }
                },
                chooseScreenshotButton,
                screenshotPreview,
                statusLabel
            }
        };

        formHost = new ContentView { Content = form };

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 4, 18, 24),
                Spacing = 14,
                Children = { hero, payeeCard, stepsCard, formHost, spinner }
            }
        };

        var footer = new VerticalStackLayout
        {
            BackgroundColor = Theme.Surface,
            Padding = new Thickness(18, 12, 18, 18),
            Children = { submitButton }
        };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Pay with GCash"), 0, 0);
        root.Add(scroll, 0, 1);
        root.Add(footer, 0, 2);

        Content = root;
    }

    private static View Step(string number, string text)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };

        grid.Add(new Label
        {
            Text = number,
            FontSize = 11,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Accent,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 1, 0, 0)
        }, 0, 0);

        grid.Add(new Label
        {
            Text = text,
            FontSize = 12.5,
            LineHeight = 1.4,
            TextColor = Theme.InkSoft
        }, 1, 0);

        return grid;
    }

    // ---------- Navigation payload ----------

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("OrderId", out var id))
        {
            orderId = id?.ToString() ?? "";
        }

        MainThread.BeginInvokeOnMainThread(async () => await LoadOrderAsync());
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (order == null && !string.IsNullOrWhiteSpace(orderId))
        {
            await LoadOrderAsync();
        }
    }

    // ---------- Data ----------

    private async Task LoadOrderAsync()
    {
        if (string.IsNullOrWhiteSpace(orderId) ||
            string.IsNullOrWhiteSpace(BuyerSession.BuyerId))
        {
            return;
        }

        try
        {
            var orders = await BuyerSession.Api
                .GetFromJsonAsync<List<BuyerOrder>>($"api/buyers/{BuyerSession.BuyerId}/orders")
                ?? new List<BuyerOrder>();

            order = orders.FirstOrDefault(o => o.Id == orderId);

            if (order == null)
            {
                Status("This order could not be found. Go back and reopen it from Your orders.", Theme.Danger);
                submitButton.IsEnabled = false;
                return;
            }

            amountLabel.Text = $"₱{order.TotalAmount:N2}";
            payeeNumberLabel.Text = string.IsNullOrWhiteSpace(order.PayeeGCashNumber)
                ? "—"
                : order.PayeeGCashNumber!;
            payeeNameLabel.Text = string.IsNullOrWhiteSpace(order.PayeeGCashName)
                ? "Store has not added an account name"
                : order.PayeeGCashName!;

            string paymentStatus = order.PaymentStatus ?? "Unpaid";

            bool alreadySubmitted = string.Equals(
                paymentStatus, "AwaitingVerification", StringComparison.OrdinalIgnoreCase);

            bool alreadyPaid = string.Equals(
                paymentStatus, "Paid", StringComparison.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(order.PayeeGCashNumber))
            {
                formHost.IsVisible = false;
                submitButton.IsEnabled = false;
                submitButton.Text = "Waiting for the seller's GCash number";
                Status("This store has not saved a GCash number yet. Ask the seller to add it, or pay cash on delivery.", Theme.Warning);
            }
            else if (alreadyPaid)
            {
                formHost.IsVisible = false;
                submitButton.IsEnabled = false;
                submitButton.Text = "Already paid";
                Status("This order is already marked as paid.", Theme.Success);
            }
            else if (alreadySubmitted)
            {
                formHost.IsVisible = false;
                submitButton.IsEnabled = false;
                submitButton.Text = "Payment under review";
                Status("You already sent this payment. The seller is checking your reference.", Theme.Success);
            }
        }
        catch (Exception ex)
        {
            Status(ex.Message, Theme.Danger);
        }
    }

    // ---------- Screenshot ----------

    private async void OnChooseScreenshotClicked(object? sender, EventArgs e)
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose your GCash receipt",
                FileTypes = FilePickerFileType.Images
            });

            if (result == null)
            {
                return;
            }

            string extension = System.IO.Path.GetExtension(result.FileName).ToLowerInvariant();

            if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            {
                Status("Choose a JPG, PNG or WEBP image.", Theme.Danger);
                return;
            }

            using var stream = await result.OpenReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);

            if (memory.Length > 5 * 1024 * 1024)
            {
                Status("That screenshot is larger than 5 MB. Try a smaller one.", Theme.Danger);
                return;
            }

            screenshotBytes = memory.ToArray();
            screenshotFileName = result.FileName;

            screenshotPreview.Source = ImageSource.FromStream(
                () => new MemoryStream(screenshotBytes!));
            screenshotPreview.IsVisible = true;
            chooseScreenshotButton.Text = "Change screenshot";
            statusLabel.IsVisible = false;
        }
        catch (Exception ex)
        {
            Status(ex.Message, Theme.Danger);
        }
    }

    // ---------- Submit ----------

    private async void OnSubmitClicked(object? sender, EventArgs e)
    {
        if (isBusy || order?.Id == null)
        {
            return;
        }

        string reference = (referenceEntry.Text ?? "").Trim();

        if (reference.Length < 4)
        {
            Status("Paste the GCash reference number so the seller can match your payment.", Theme.Danger);
            return;
        }

        try
        {
            SetBusy(true);

            using var form = new MultipartFormDataContent
            {
                { new StringContent(BuyerSession.BuyerId), "buyerId" },
                { new StringContent(reference), "reference" }
            };

            if (screenshotBytes != null)
            {
                var image = new ByteArrayContent(screenshotBytes);
                image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                form.Add(image, "file", screenshotFileName);
            }

            using var response = await BuyerSession.Api.PostAsync(
                $"api/orders/{order.Id}/payment-proof",
                form);

            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync();

                if (body.TrimStart().StartsWith("{"))
                {
                    try
                    {
                        using var document = JsonDocument.Parse(body);
                        body = document.RootElement.TryGetProperty("message", out var message)
                            ? message.GetString() ?? body
                            : body;
                    }
                    catch (JsonException)
                    {
                        // fall through with the raw body
                    }
                }

                Status(string.IsNullOrWhiteSpace(body)
                    ? "The payment could not be submitted. Try again."
                    : body, Theme.Danger);

                return;
            }

            formHost.IsVisible = false;
            submitButton.IsEnabled = false;
            submitButton.Text = "Payment submitted";

            await DisplayAlertAsync(
                "Payment submitted",
                "The seller will check your GCash reference and confirm the order.",
                "OK");

            await Shell.Current.GoToAsync(nameof(BuyerOrdersPage));
        }
        catch (HttpRequestException)
        {
            Status("Cannot reach the FishGo server. Check that the API is running.", Theme.Danger);
        }
        catch (TaskCanceledException)
        {
            Status("The server took too long to respond.", Theme.Danger);
        }
        catch (Exception ex)
        {
            Status(ex.Message, Theme.Danger);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------- Helpers ----------

    private void SetBusy(bool busy)
    {
        isBusy = busy;
        spinner.IsVisible = busy;
        spinner.IsRunning = busy;
        submitButton.IsEnabled = !busy;
        submitButton.Text = busy ? "Sending…" : "I have sent the payment";
        chooseScreenshotButton.IsEnabled = !busy;
    }

    private void Status(string message, Color color)
    {
        statusLabel.Text = message;
        statusLabel.TextColor = color;
        statusLabel.IsVisible = true;
    }
}
