// Nestation New City CC BY-NC 3.0
using System.Text.RegularExpressions;

namespace Content.Server._Nestation.Residents;

public static class ResidentText
{
    private static readonly Regex GenderMarker = new(@"<([^<>|]*)\|([^<>|]*)>", RegexOptions.Compiled);

    public static string Gender(string text, bool female)
    {
        return GenderMarker.Replace(text, match => female ? match.Groups[2].Value : match.Groups[1].Value);
    }
}
