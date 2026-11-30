namespace PNMaterialsClient.Views.Controls;

public sealed partial class ExpandableTextBox : UserControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(string), typeof(ExpandableTextBox),
            new PropertyMetadata(defaultValue: null));

    public string? Header
    {
        get => (string?)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(ExpandableTextBox),
            new PropertyMetadata(string.Empty));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public static readonly DependencyProperty MaxLengthProperty =
        DependencyProperty.Register(nameof(MaxLength), typeof(int), typeof(ExpandableTextBox),
            new PropertyMetadata(0));

    public int MaxLength
    {
        get => (int)GetValue(MaxLengthProperty);
        set => SetValue(MaxLengthProperty, value);
    }

    public static readonly DependencyProperty CanEditTextProperty =
        DependencyProperty.Register(nameof(CanEditText), typeof(bool), typeof(ExpandableTextBox),
            new PropertyMetadata(false));

    public bool CanEditText
    {
        get => (bool)GetValue(CanEditTextProperty);
        set => SetValue(CanEditTextProperty, value);
    }

    public ExpandableTextBox()
    {
        InitializeComponent();
        ExpandButton.Checked += OnExpansionChanged;
        ExpandButton.Unchecked += OnExpansionChanged;
        UpdateExpansion();
    }

    private void OnExpansionChanged(object sender, RoutedEventArgs e)
    {
        UpdateExpansion();
    }

    private void UpdateExpansion()
    {
        var isExpanded = ExpandButton.IsChecked == true;
        Editor.TextWrapping = isExpanded ? TextWrapping.Wrap : TextWrapping.NoWrap;
        Editor.MaxHeight = isExpanded ? double.PositiveInfinity : 64;
        ExpandButtonLabel.Text = isExpanded ? "Свернуть" : "Развернуть";
    }

    private string FormatCounter(string? text, int maxLength)
    {
        var length = text?.Length ?? 0;
        return maxLength > 0 ? $"{length}/{maxLength}" : length.ToString();
    }
}
