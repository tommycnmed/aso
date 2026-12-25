namespace AppCore.Application.DTOs
{
    public class TranslatorMessageDto
    {
        public string Text { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public string? Language { get; set; }
        public object[]? Args { get; set; }
    }
}
