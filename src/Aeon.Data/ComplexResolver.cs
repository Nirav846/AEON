using System;
using System.Collections.Generic;
using System.Linq;

namespace Aeon.Data;

public static class ComplexResolver
{
    public static (Complex? Complex, bool Redirected) Resolve(IReadOnlyList<Complex> complexes, IReadOnlyDictionary<string, int>? redirects, int id)
    {
        var direct = complexes.FirstOrDefault(x => x.Id == id);
        if (direct is not null)
            return (direct, false);

        if (redirects is not null && redirects.TryGetValue(id.ToString(), out var targetId))
        {
            var target = complexes.FirstOrDefault(x => x.Id == targetId);
            if (target is not null)
                return (target, true);
        }

        return (null, false);
    }
}
