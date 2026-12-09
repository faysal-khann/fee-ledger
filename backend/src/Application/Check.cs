using System;
using System.Collections.Generic;
using System.Text;

using Domain;

namespace Application;

internal static class Check
{
    public static RuleException Invalid(string message) => new(ErrorKind.Invalid, message);

    public static string Required(string? value, string field)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw Invalid($"{field} is required.");
        if (text.Length > 200) throw Invalid($"{field} is too long.");
        return text;
    }
}