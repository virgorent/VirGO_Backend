using System.Diagnostics;
using VirGo.Application.Moderation;

namespace VirGo.UnitTests;

/// <summary>Spec 104: detección de lenguaje ofensivo sin bloquear palabras inocentes.</summary>
public sealed class TextModerationTests
{
    [Theory]
    [InlineData("Fiesta de pendejos")]
    [InlineData("eres un PENDEJO")]
    [InlineData("pendéjo")]
    [InlineData("p3nd3jo")]
    [InlineData("put4")]
    [InlineData("put@ madre")]
    [InlineData("putaaaa")]
    [InlineData("p u t a")]
    [InlineData("p.u.t.a")]
    [InlineData("Qué chingados")]
    [InlineData("vete a la verga")]
    [InlineData("hijo de puta")]
    [InlineData("coño")]
    [InlineData("este lugar es una mierda")]
    [InlineData("cabrones")]
    [InlineData("alv")]
    [InlineData("What the FUCK")]
    [InlineData("maricón")]
    public void DetectsEvasions(string text)
    {
        Assert.True(TextModeration.IsOffensive(text), text);
    }

    [Theory]
    [InlineData("Salón para computadoras y proyectores")]
    [InlineData("Resolvimos la disputa del contrato")]
    [InlineData("Escultura de hielo en la entrada")]
    [InlineData("Jardín El Vergel")]
    [InlineData("Me da vergüenza llegar tarde")]
    [InlineData("Viaje a Calcuta")]
    [InlineData("Constitución de la empresa")]
    [InlineData("Pastel de coco")]
    [InlineData("Cono de helado")]
    [InlineData("Mesa de pericia")]
    [InlineData("Ana Culebro")]
    [InlineData("Escuela Pública 12")]
    [InlineData("Pinche de cocina")]
    [InlineData("Peras y manzanas")]
    [InlineData("Shiitake al ajillo")]
    [InlineData("Count Basie tributo")]
    [InlineData("Recoger los centros de mesa")]
    [InlineData("Acoger a los invitados")]
    public void InnocentWordsPass(string text)
    {
        Assert.False(TextModeration.IsOffensive(text), text);
    }

    [Theory]
    [InlineData("Mesa 15")]
    [InlineData("XV años de Sofía")]
    [InlineData("Salón 4 Vientos")]
    [InlineData("Boda 2027 - 300 invitados")]
    [InlineData("+52 442 000 0001")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void NormalTextWithNumbersPasses(string? text)
    {
        Assert.False(TextModeration.IsOffensive(text));
    }

    [Fact]
    public void CheckAddsAFieldErrorWithoutEchoingTheText()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        TextModeration.Check(errors, "description", "un lugar de mierda");

        var message = Assert.Single(errors["description"]);
        Assert.Equal(TextModeration.ErrorMessage, message);
        Assert.DoesNotContain("mierda", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CheckKeepsAnEarlierErrorOfTheSameField()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["name"] = ["Demasiado largo."] };

        TextModeration.Check(errors, "name", "puto");

        Assert.Equal(["Demasiado largo."], errors["name"]);
    }

    [Fact]
    public void CheckIgnoresCleanText()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        TextModeration.Check(errors, "name", "Boda de Ana y Luis");

        Assert.Empty(errors);
    }

    [Fact]
    public void LongTextIsCheckedQuickly()
    {
        var text = string.Join(' ', Enumerable.Repeat("Salón con jardín, terraza y estacionamiento", 50));
        TextModeration.IsOffensive(text);

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 100; i++)
        {
            TextModeration.IsOffensive(text);
        }

        watch.Stop();
        // En local tarda ~0.7 ms; el margen evita fallos falsos en los runners del CI, más lentos.
        Assert.True(watch.Elapsed.TotalMilliseconds / 100 < 5, $"{watch.Elapsed.TotalMilliseconds / 100:F3} ms por texto");
    }
}
