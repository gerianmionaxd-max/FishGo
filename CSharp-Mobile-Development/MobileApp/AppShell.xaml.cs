using MobileApp.Pages.Seller;
using MobileApp.Pages.Buyer;

namespace MobileApp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Seller flow. Authentication itself lives on the AuthPage shell route.
        Routing.RegisterRoute(nameof(SellerDashboardPage), typeof(SellerDashboardPage));
        Routing.RegisterRoute(nameof(ProductListPage), typeof(ProductListPage));
        Routing.RegisterRoute(nameof(AddProductPage), typeof(AddProductPage));
        Routing.RegisterRoute(nameof(EditProductPage), typeof(EditProductPage));
        Routing.RegisterRoute(nameof(SellerOrderPage), typeof(SellerOrderPage));
        Routing.RegisterRoute(nameof(SellerOrderDetailsPage), typeof(SellerOrderDetailsPage));
        Routing.RegisterRoute(nameof(SellerAnalyticsPage), typeof(SellerAnalyticsPage));
        Routing.RegisterRoute(nameof(SellerProfilePage), typeof(SellerProfilePage));

        // Buyer flow.
        Routing.RegisterRoute(nameof(BuyerHomePage), typeof(BuyerHomePage));
        Routing.RegisterRoute(nameof(BuyerCartPage), typeof(BuyerCartPage));
        Routing.RegisterRoute(nameof(BuyerOrdersPage), typeof(BuyerOrdersPage));
        Routing.RegisterRoute(nameof(BuyerFavoritesPage), typeof(BuyerFavoritesPage));
        Routing.RegisterRoute(nameof(BuyerProfilePage), typeof(BuyerProfilePage));
        Routing.RegisterRoute(nameof(BuyerProfileDetailsPage), typeof(BuyerProfileDetailsPage));
        Routing.RegisterRoute(nameof(BuyerPaymentPage), typeof(BuyerPaymentPage));
    }
}
