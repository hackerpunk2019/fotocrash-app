namespace FotoCrash.App.Models;

public sealed record VerbaleOption(VerbaleTipo Tipo, string DisplayName, string TemplateRelativePath);

/// <summary>
/// Catalogo verbali: path relativi a Assets/Templates (separatore / OK su Windows).
/// </summary>
public static class VerbaleCatalog
{
    public const string FolderName = "Verbali";

    public static IReadOnlyList<VerbaleOption> Options { get; } =
    [
        new(VerbaleTipo.Individuazione,
            "Individuazione fotografica",
            $"{FolderName}/FFI_Verbale.docx"),
        new(VerbaleTipo.DispositivoConsegnato,
            "Acquisizione dispositivo consegnato",
            $"{FolderName}/FFI_Verbale_DispositivoConsegnato.docx"),
        new(VerbaleTipo.Sequestro,
            "Sequestro penale",
            $"{FolderName}/FFI_Verbale_Sequestro.docx"),
        new(VerbaleTipo.ServizioDanneggiamento,
            "Relazione di servizio / danneggiamento",
            $"{FolderName}/FFI_Verbale_ServizioDanneggiamento.docx")
    ];

    public static VerbaleOption Get(VerbaleTipo tipo) =>
        Options.FirstOrDefault(o => o.Tipo == tipo) ?? Options[0];

    public static string GetTemplateRelativePath(VerbaleTipo tipo) =>
        Get(tipo).TemplateRelativePath;
}
