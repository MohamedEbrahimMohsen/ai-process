using System.Text;

namespace E3A.Domain.Engineers;

public static class EngineerSlugGenerator
{
    public static string Generate(string displayName)
    {
        var builder = new StringBuilder();

        foreach (var character in displayName)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var slug = builder.ToString().TrimEnd('-');

        if (slug.Length > Engineer.SlugMaxLength)
        {
            slug = slug[..Engineer.SlugMaxLength].TrimEnd('-');
        }

        return slug;
    }
}
