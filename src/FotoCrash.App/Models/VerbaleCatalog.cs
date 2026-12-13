namespace FotoCrash.App.Models;

/// <summary>
/// Path template verbali relativi a Assets/Templates.
/// Allineato alle voci del select in EditorViewModel.VerbaleTipoOptions.
/// </summary>
public static class VerbaleCatalog
{
    public const string FolderName = "Verbali";

    public const string IndividuazioneFile = $"{FolderName}/FFI_Verbale.docx";
    public const string DispositivoConsegnatoFile = $"{FolderName}/FFI_Verbale_DispositivoConsegnato.docx";
    public const string ServizioDanneggiamentoFile = $"{FolderName}/FFI_Verbale_ServizioDanneggiamento.docx";
    public const string SequestroFile = $"{FolderName}/FFI_Verbale_Sequestro.docx";

    public static string GetTemplateRelativePath(VerbaleTipo tipo) => tipo switch
    {
        VerbaleTipo.ServizioDanneggiamento => ServizioDanneggiamentoFile,
        VerbaleTipo.DispositivoConsegnato => DispositivoConsegnatoFile,
        _ => DispositivoConsegnatoFile
    };
}
