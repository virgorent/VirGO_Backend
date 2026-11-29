using VirGo.Application.Common;

namespace VirGo.Api.Paging;

/// <summary>Valida <c>page</c> y <c>pageSize</c> de la consulta y arma el bloque <c>page</c> de la respuesta (spec 103).</summary>
public static class PageQuery
{
    /// <summary>Devuelve los errores por campo; si no hay, <paramref name="request"/> trae la página pedida.</summary>
    public static Dictionary<string, string[]> TryCreate(int? page, int? pageSize, out PageRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var number = page ?? 1;
        var size = pageSize ?? PageRequest.DefaultSize;
        if (number is < 1 or > PageRequest.MaxNumber)
        {
            errors["page"] = [$"page debe estar entre 1 y {PageRequest.MaxNumber}."];
        }

        if (size is < 1 or > PageRequest.MaxSize)
        {
            errors["pageSize"] = [$"pageSize debe estar entre 1 y {PageRequest.MaxSize}."];
        }

        request = errors.Count == 0 ? new PageRequest(number, size) : PageRequest.First;
        return errors;
    }

    public static object Meta<T>(PagedList<T> list) => new { number = list.Page.Number, size = list.Page.Size, hasMore = list.HasMore };
}
