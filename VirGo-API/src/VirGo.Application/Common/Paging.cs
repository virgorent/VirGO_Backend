namespace VirGo.Application.Common;

/// <summary>
/// Página pedida por el cliente (spec 103). Los repositorios leen <see cref="Fetch"/> elementos
/// a partir de <see cref="Skip"/>: uno más que el tamaño, para saber si hay otra página sin contar.
/// </summary>
public sealed class PageRequest
{
    public const int DefaultSize = 100;
    public const int MaxSize = 100;

    /// <summary>Tope de página: con <see cref="MaxSize"/> limita el salto a 50 000 documentos.</summary>
    public const int MaxNumber = 500;

    public PageRequest(int number, int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, MaxNumber);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, MaxSize);
        Number = number;
        Size = size;
    }

    public static PageRequest First { get; } = new(1, DefaultSize);

    public int Number { get; }

    public int Size { get; }

    public int Skip => (Number - 1) * Size;

    public int Fetch => Size + 1;

    /// <summary>Texto estable para llaves de caché.</summary>
    public string Key => $"{Number}:{Size}";
}

/// <summary>Página ya recortada, con el aviso de si quedan más elementos.</summary>
public sealed class PagedList<T>
{
    internal PagedList(IReadOnlyList<T> items, PageRequest page, bool hasMore)
    {
        Items = items;
        Page = page;
        HasMore = hasMore;
    }

    public IReadOnlyList<T> Items { get; }

    public PageRequest Page { get; }

    public bool HasMore { get; }
}

public static class PagedList
{
    /// <summary>Recibe lo que leyó el repositorio (hasta <see cref="PageRequest.Fetch"/>) y lo recorta.</summary>
    public static PagedList<T> From<T>(IReadOnlyList<T> fetched, PageRequest page) =>
        new(fetched.Take(page.Size).ToArray(), page, fetched.Count > page.Size);
}
