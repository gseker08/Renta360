using System.Windows.Input;

namespace Renta360.Mobile.Controls;

/// <summary>Mavi başlıktaki geri düğmesi, başlık, alt başlık ve sağdaki isteğe bağlı öğe.</summary>
[ContentProperty(nameof(Trailing))]
public class PageHeader : Grid
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(PageHeader), "", propertyChanged: (b, _, n) => ((PageHeader)b)._title.Text = (string?)n);
    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(
        nameof(Subtitle), typeof(string), typeof(PageHeader), "", propertyChanged: (b, _, n) =>
        {
            var h = (PageHeader)b;
            h._subtitle.Text = (string?)n;
            h._subtitle.IsVisible = !string.IsNullOrEmpty((string?)n);
        });
    public static readonly BindableProperty TitleSizeProperty = BindableProperty.Create(
        nameof(TitleSize), typeof(double), typeof(PageHeader), 20d, propertyChanged: (b, _, n) => ((PageHeader)b)._title.FontSize = (double)n);
    public static readonly BindableProperty ShowBackProperty = BindableProperty.Create(
        nameof(ShowBack), typeof(bool), typeof(PageHeader), true, propertyChanged: (b, _, n) => ((PageHeader)b)._back.IsVisible = (bool)n);
    public static readonly BindableProperty BackCommandProperty = BindableProperty.Create(
        nameof(BackCommand), typeof(ICommand), typeof(PageHeader));

    private readonly Button _back = new()
    {
        ImageSource = "ic_back_white.png", BackgroundColor = Palette.Deep, CornerRadius = 14, Padding = 0,
        WidthRequest = 44, HeightRequest = 44, MinimumHeightRequest = 44, MinimumWidthRequest = 44,
        VerticalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 12, 0),
    };
    private readonly Label _title = new() { TextColor = Colors.White, FontFamily = "ArchivoWide", FontSize = 20, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 };
    private readonly Label _subtitle = new() { TextColor = Color.FromArgb("#DCE2FF"), FontSize = 13, IsVisible = false, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 };
    private View? _trailing;

    public PageHeader()
    {
        ColumnDefinitions = new ColumnDefinitionCollection(new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto));
        MinimumHeightRequest = 44;
        SemanticProperties.SetDescription(_back, "Geri");
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level1);
        _back.Clicked += async (_, _) =>
        {
            if (BackCommand is not null) BackCommand.Execute(null);
            else await Shell.Current.GoToAsync("..");
        };
        var texts = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { _title, _subtitle } };
        this.Add(_back);
        this.Add(texts, 1);
    }

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Subtitle { get => (string?)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public double TitleSize { get => (double)GetValue(TitleSizeProperty); set => SetValue(TitleSizeProperty, value); }
    public bool ShowBack { get => (bool)GetValue(ShowBackProperty); set => SetValue(ShowBackProperty, value); }

    /// <summary>Verilmezse bir önceki sayfaya dönülür.</summary>
    public ICommand? BackCommand { get => (ICommand?)GetValue(BackCommandProperty); set => SetValue(BackCommandProperty, value); }

    public View? Trailing
    {
        get => _trailing;
        set
        {
            if (_trailing is not null) Remove(_trailing);
            _trailing = value;
            if (value is null) return;
            value.Margin = new Thickness(10, 0, 0, 0);
            value.VerticalOptions = LayoutOptions.Center;
            this.Add(value, 2);
        }
    }
}
