using System.Text;

namespace Railine
{
    /// <summary>Culture-independent Turkish alphabetical search key.</summary>
    public static class TurkishSearchKey
    {
        const string TrOrder = "abcçdefgğhıijklmnoöprsştuüvyz";

        public static string Create(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            // Handle Turkish I explicitly before invariant lowercasing so that
            // dotted capital İ never expands to an i + combining-dot sequence.
            text = text.Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant();

            var sb = new StringBuilder(text.Length);
            foreach (char ch in text)
            {
                int index = TrOrder.IndexOf(ch);
                sb.Append(index >= 0 ? (char)('a' + index) : ch);
            }
            return sb.ToString();
        }
    }
}
