using Microsoft.Maui.Controls.Shapes;

namespace Renta360.Mobile.Controls;

/// <summary>Alt gezinme: dört sekme ve ortada "Yeni kiralama". Shell'in kendi sekme çubuğu gizlidir.</summary>
public class BottomNav : Grid
{
    public static readonly BindableProperty CurrentProperty = BindableProperty.Create(
        nameof(Current), typeof(string), typeof(BottomNav), "", propertyChanged: (b, _, _) => ((BottomNav)b).Build());
    public static readonly BindableProperty CanCreateProperty = BindableProperty.Create(
        nameof(CanCreate), typeof(bool), typeof(BottomNav), false, propertyChanged: (b, _, _) => ((BottomNav)b).Build());

    private static readonly (string Route, string Title, string Icon)[] Tabs =
    {
        ("today", "Bugün", "home"), ("rentals", "Kiralamalar", "doc"), ("vehicles", "Araçlar", "car"), ("customers", "Müşteriler", "users"),
    };

    public string Current { get => (string)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }

    /// <summary>Kullanıcı kiralama açabiliyorsa ortadaki düğme görünür.</summary>
    public bool CanCreate { get => (bool)GetValue(CanCreateProperty); set => SetValue(CanCreateProperty, value); }

    private void Build()
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        SafeAreaEdges = SafeAreaEdges.None;

        var bar = new Border
        {
            BackgroundColor = Colors.White, StrokeThickness = 0, Margin = new Thickness(0, 26, 0, 0), Padding = new Thickness(6, 0),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(26, 26, 0, 0) },
        };
        var row = new Grid(); // Alt sistem çubuğunun payını kendisi ekler.
        var count = CanCreate ? 5 : 4;
        for (var i = 0; i < count; i++) row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var i = 0; i < Tabs.Length; i++) row.Add(TabItem(Tabs[i]), CanCreate && i > 1 ? i + 1 : i);
        bar.Content = row;
        this.Add(bar);

        if (!CanCreate) return;
        var plus = new Button
        {
            ImageSource = "ic_plus_ink.png", BackgroundColor = Palette.Amber, CornerRadius = 20, Padding = 0,
            WidthRequest = 60, HeightRequest = 60, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start,
            Shadow = new Shadow { Brush = Palette.Ink, Opacity = .25f, Radius = 14, Offset = new Point(0, 6) },
        };
        SemanticProperties.SetDescription(plus, "Yeni kiralama");
        plus.Clicked += async (_, _) => await Shell.Current.GoToAsync("newrental");
        this.Add(plus);
    }

    private View TabItem((string Route, string Title, string Icon) tab)
    {
        var on = tab.Route == Current;
        var item = new VerticalStackLayout
        {
            Spacing = 4, HeightRequest = 72, Padding = new Thickness(0, 15, 0, 0), BackgroundColor = Colors.Transparent,
            Children =
            {
                new Image { Source = $"ic_{tab.Icon}_{(on ? "blue" : "muted")}.png", HeightRequest = 22, WidthRequest = 22, HorizontalOptions = LayoutOptions.Center },
                new Label
                {
                    Text = tab.Title, FontSize = 11, LineBreakMode = LineBreakMode.NoWrap, HorizontalOptions = LayoutOptions.Center,
                    FontFamily = on ? "ArchivoBold" : "ArchivoSemiBold", TextColor = on ? Palette.Blue : Palette.Muted,
                },
            },
        };
        SemanticProperties.SetDescription(item, on ? $"{tab.Title}, seçili sekme" : $"{tab.Title} sekmesi");
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => { if (!on) await Shell.Current.GoToAsync($"//main/{tab.Route}", false); };
        item.GestureRecognizers.Add(tap);
        return item;
    }
}
