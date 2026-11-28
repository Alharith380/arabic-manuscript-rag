using System.Text;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// Sample OCR output, written the way the provider returns it (markdown with tables, marginal
/// notes, lists, footnote markers and page artifacts).
/// </summary>
internal static class Fixtures
{
    public const string ArabicPage = """
# كتاب الطهارة

## باب المياه

قال المؤلف رحمه الله: الماء الطهور هو الباقي على أصل خلافته، وقد ذكر الفقهاء أن الماء قسمان: طهور ونجس.

> هامش: قوله «الباقي على أصل خلافته» أي لم يتغير بأحد الأوصاف.

| الباب | الحكم | الدليل |
| --- | --- | --- |
| الماء القليل | ينجس بالملاقاة | حديث القلتين |
| الماء الكثير | لا ينجس إلا بالتغير | الإجماع |

1. الأول: ما ذكره في المتن.
2. الثاني: ما ذكره في الشرح.

[^1]: أخرجه أبو داود.

---
12
""";

    /// <summary>Second page, used to check page numbers and offsets across pages.</summary>
    public const string SecondArabicPage = """
## باب النجاسات

النجاسة هي كل مستقذر يمنع صحة الصلاة، وقد فصل الفقهاء أحكامها في المتن.
""";

    /// <summary>Long markdown table with a header row, used for table splitting checks.</summary>
    public static string LongTable(int rows)
    {
        var builder = new StringBuilder();
        builder.Append("| المجلد | الصفحة | المسألة |\n");
        builder.Append("| --- | --- | --- |\n");

        for (var row = 1; row <= rows; row++)
        {
            builder.Append($"| {row} | {row * 10} | مسألة رقم {row} في كتاب الطهارة باب المياه |\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>Several paragraphs of the same kind, separated by blank lines.</summary>
    public static string Paragraphs(int count)
    {
        var builder = new StringBuilder();

        for (var paragraph = 1; paragraph <= count; paragraph++)
        {
            if (paragraph > 1)
                builder.Append("\n\n");

            builder.Append($"الفقرة رقم {paragraph} في المتن وفيها كلام للفقهاء على مسألة الماء الطهور ");
            builder.Append("وهي مسألة طويلة نسبياً يقصد بها اختبار دمج الفقرات المتشابهة في مقطع واحد.");
        }

        return builder.ToString();
    }
}
