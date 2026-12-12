using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using AdministracionSenderistas.Services;
using AdministracionSenderistas.ViewModels;

namespace AdministracionSenderistas.Views;

public partial class RequisitosWorkspaceView : UserControl
{
    public RequisitosWorkspaceView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) => RenderWhatsAppPreview();
    }

    private DashboardViewModel? _subscribedVm;

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnVmPropertyChanged;
        }

        _subscribedVm = DataContext as DashboardViewModel;
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged += OnVmPropertyChanged;
        }

        RenderWhatsAppPreview();
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardViewModel.FormRequisitoSenderismo) ||
            e.PropertyName == nameof(DashboardViewModel.SelectedRequisitoSenderismo))
        {
            RenderWhatsAppPreview();
        }
    }

    private void OnEquipoTextChanged(object? sender, TextChangedEventArgs e)
    {
        RenderWhatsAppPreview();
    }

    private void RenderWhatsAppPreview()
    {
        if (WhatsAppPreviewBlock == null) return;

        string text = EquipoTextBox?.Text
            ?? _subscribedVm?.FormRequisitoSenderismo?.EquipoRequerido
            ?? string.Empty;

        var inlines = WhatsAppPreviewBlock.Inlines;
        if (inlines == null) return;
        inlines.Clear();

        if (string.IsNullOrWhiteSpace(text))
        {
            inlines.Add(new Run("Escribe el equipo requerido a la derecha para ver aquí cómo lucirá en WhatsApp…")
            {
                FontStyle = FontStyle.Italic,
                Foreground = new SolidColorBrush(Color.Parse("#A7F3D0"))
            });
            return;
        }

        var segments = WhatsAppMarkdownHelper.ParseSegments(text);
        foreach (var seg in segments)
        {
            var run = new Run(seg.Text);
            if (seg.IsBold)
                run.FontWeight = FontWeight.Bold;
            if (seg.IsItalic)
                run.FontStyle = FontStyle.Italic;
            if (seg.IsStrikethrough)
                run.TextDecorations = TextDecorations.Strikethrough;
            inlines.Add(run);
        }
    }

    private void ApplyWrapFormat(string marker, string placeholder)
    {
        if (EquipoTextBox == null) return;

        string current = EquipoTextBox.Text ?? string.Empty;
        var (newText, selStart, selLen) = WhatsAppMarkdownHelper.WrapSelection(
            current,
            EquipoTextBox.SelectionStart,
            EquipoTextBox.SelectionEnd,
            marker,
            placeholder);

        UpdateEquipoText(newText, selStart, selStart + selLen);
    }

    private void UpdateEquipoText(string newText, int selStart, int selEnd)
    {
        if (EquipoTextBox == null) return;

        EquipoTextBox.Text = newText;
        if (_subscribedVm?.FormRequisitoSenderismo != null)
        {
            _subscribedVm.FormRequisitoSenderismo.EquipoRequerido = newText;
        }

        EquipoTextBox.Focus();
        EquipoTextBox.SelectionStart = Math.Clamp(selStart, 0, newText.Length);
        EquipoTextBox.SelectionEnd = Math.Clamp(selEnd, 0, newText.Length);
        RenderWhatsAppPreview();
    }

    private void OnBoldClick(object? sender, RoutedEventArgs e)
        => ApplyWrapFormat("*", "texto en negrita");

    private void OnItalicClick(object? sender, RoutedEventArgs e)
        => ApplyWrapFormat("_", "texto en cursiva");

    private void OnStrikeClick(object? sender, RoutedEventArgs e)
        => ApplyWrapFormat("~", "texto tachado");

    private void OnSectionClick(object? sender, RoutedEventArgs e)
    {
        if (EquipoTextBox == null) return;

        string current = EquipoTextBox.Text ?? string.Empty;
        var (newText, selStart, selLen) = WhatsAppMarkdownHelper.InsertSectionHeader(
            current,
            EquipoTextBox.CaretIndex);

        UpdateEquipoText(newText, selStart, selStart + selLen);
    }

    private void OnBulletClick(object? sender, RoutedEventArgs e)
    {
        if (EquipoTextBox == null) return;

        string current = EquipoTextBox.Text ?? string.Empty;
        var (newText, caretPos) = WhatsAppMarkdownHelper.ToggleBulletLines(
            current,
            EquipoTextBox.SelectionStart,
            EquipoTextBox.SelectionEnd);

        UpdateEquipoText(newText, caretPos, caretPos);
    }

    private void OnEmojiClick(object? sender, RoutedEventArgs e)
    {
        if (EquipoTextBox == null || sender is not Button btn || btn.Tag is not string emoji)
            return;

        string current = EquipoTextBox.Text ?? string.Empty;
        int start = Math.Clamp(Math.Min(EquipoTextBox.SelectionStart, EquipoTextBox.SelectionEnd), 0, current.Length);
        int end = Math.Clamp(Math.Max(EquipoTextBox.SelectionStart, EquipoTextBox.SelectionEnd), 0, current.Length);

        string newText = current.Remove(start, end - start).Insert(start, emoji);
        int caret = start + emoji.Length;
        UpdateEquipoText(newText, caret, caret);
    }

    private void OnCleanHtmlClick(object? sender, RoutedEventArgs e)
    {
        if (EquipoTextBox == null) return;

        string current = EquipoTextBox.Text ?? string.Empty;
        string cleaned = WhatsAppMarkdownHelper.HtmlToWhatsAppMarkdown(current);
        UpdateEquipoText(cleaned, cleaned.Length, cleaned.Length);
    }

    private async void OnCopyWhatsAppClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            var clipboard = topLevel?.Clipboard;
            if (clipboard == null) return;

            string body = EquipoTextBox?.Text
                ?? _subscribedVm?.FormRequisitoSenderismo?.EquipoRequerido
                ?? string.Empty;
            string payload = $"🎒 *Equipo e Instrucciones:*\n{body.Trim()}";
            await clipboard.SetTextAsync(payload);

            if (CopyWhatsAppButtonText != null)
            {
                CopyWhatsAppButtonText.Text = "✅ Copiado";
                await Task.Delay(1800);
                CopyWhatsAppButtonText.Text = "📋 Copiar";
            }
        }
        catch { }
    }
}
