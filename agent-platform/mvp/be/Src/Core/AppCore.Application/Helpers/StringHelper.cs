using System.Globalization;
using System.Text;

namespace AppCore.Application.Helpers
{
    public static class StringHelper
    {
        public static string RemoveVietnameseDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var vietnameseChars = new[]
            {
                "aAeEoOuUiIdDyY",
                "áàạảãâấầậẩẫăắằặẳẵ",
                "ÁÀẠẢÃÂẤẦẬẨẪĂẮẰẶẲẴ",
                "éèẹẻẽêếềệểễ",
                "ÉÈẸẺẼÊẾỀỆỂỄ",
                "óòọỏõôốồộổỗơớờợởỡ",
                "ÓÒỌỎÕÔỐỒỘỔỖƠỚỜỢỞỠ",
                "úùụủũưứừựửữ",
                "ÚÙỤỦŨƯỨỪỰỬỮ",
                "íìịỉĩ",
                "ÍÌỊỈĨ",
                "đ",
                "Đ",
                "ýỳỵỷỹ",
                "ÝỲỴỶỸ"
            };

            var result = new StringBuilder(text);
            
            for (int i = 1; i < vietnameseChars.Length; i++)
            {
                foreach (char c in vietnameseChars[i])
                {
                    result.Replace(c, vietnameseChars[0][i - 1]);
                }
            }
            
            return result.ToString();
        }

        public static string ToIdentifier(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var withoutDiacritics = RemoveVietnameseDiacritics(text);

            var lowerCase = withoutDiacritics.ToLower();

            lowerCase = lowerCase.Replace("xa ", "").Replace("phuong ", "");

            var identifier = lowerCase.Replace(" ", "_");
            
            var cleaned = new StringBuilder();
            foreach (var c in identifier)
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    cleaned.Append(c);
                }
            }
            
            return cleaned.ToString();
        }
    }
}
