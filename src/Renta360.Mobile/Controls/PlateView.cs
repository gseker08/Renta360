using Microsoft.Maui.Controls.Shapes;

namespace Renta360.Mobile.Controls;

/// <summary>Türk plakası görünümünde etiket.</summary>
public class PlateView : Border
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(PlateView), "", propertyChanged: (b, _, n) =>
        {
            var v = (PlateView)b;
            v._text.Text = (string?)n;
            SemanticProperties.SetDescription(v, $"Plaka {n}");
        });
    public static readonly BindableProperty SizeProperty = BindableProperty.Create(
        nameof(Size), typeof(double), typeof(PlateView), 13d, propertyChanged: (b, _, _) => ((PlateView)b).Resize());

    private readonly Label _tr = new() { Text = "TR", TextColor = Colors.White, FontFamily = "ArchivoBold", VerticalTextAlignment = TextAlignment.End };
    private readonly Label _text = new() { TextColor = Palette.Ink, FontFamily = "ArchivoPlate", CharacterSpacing = .4, LineBreakMode = LineBreakMode.NoWrap, VerticalTextAlignment = TextAlignment.Center };
    private readonly Grid _strip = new() { BackgroundColor = Palette.Deep };

    public PlateView()
    {
        BackgroundColor = Colors.White;
        Stroke = Palette.Ink;
        StrokeThickness = 1.2;
        StrokeShape = new RoundRectangle { CornerRadius = 4 };
        Padding = 0;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        _strip.Add(_tr);
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) } };
        grid.Add(_strip);
        grid.Add(_text, 1);
        Content = grid;
        Resize();
    }

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    private void Resize()
    {
        _text.FontSize = Size;
        _text.Margin = new Thickness(Size * .45, Size * .2);
        _tr.FontSize = Math.Max(7, Size * .5);
        _tr.Margin = new Thickness(3, 0, 3, 1);
    }
}
