using System.IO;
using System.Runtime.InteropServices;

namespace FotoCrash.App.Helpers;

/// <summary>
/// Esporta DOCX→PDF via Microsoft Word se installato (COM). Portable: nessun requisito se Word manca.
/// </summary>
public static class WordPdfExporter
{
    public static bool TryExport(string docxPath, out string pdfPath, out string? error)
    {
        pdfPath = Path.ChangeExtension(docxPath, ".pdf");
        error = null;
        if (!File.Exists(docxPath))
        {
            error = "Documento Word non trovato.";
            return false;
        }

        object? wordApp = null;
        object? docs = null;
        object? doc = null;
        try
        {
            var type = Type.GetTypeFromProgID("Word.Application");
            if (type is null)
            {
                error = "Microsoft Word non risulta installato su questo PC.";
                return false;
            }

            wordApp = Activator.CreateInstance(type);
            if (wordApp is null)
            {
                error = "Impossibile avviare Word.";
                return false;
            }

            wordApp.GetType().InvokeMember(
                "Visible",
                System.Reflection.BindingFlags.SetProperty,
                null,
                wordApp,
                [false]);

            docs = wordApp.GetType().InvokeMember(
                "Documents",
                System.Reflection.BindingFlags.GetProperty,
                null,
                wordApp,
                null);

            doc = docs!.GetType().InvokeMember(
                "Open",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                docs,
                [docxPath, false, true]);

            // wdFormatPDF = 17
            doc!.GetType().InvokeMember(
                "SaveAs2",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                doc,
                [pdfPath, 17]);

            return File.Exists(pdfPath);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            ErrorLog.Write("WordPdfExporter", ex);
            return false;
        }
        finally
        {
            TryCom(doc, "Close", [false]);
            TryCom(wordApp, "Quit", null);
            if (doc is not null) Marshal.FinalReleaseComObject(doc);
            if (docs is not null) Marshal.FinalReleaseComObject(docs);
            if (wordApp is not null) Marshal.FinalReleaseComObject(wordApp);
        }
    }

    private static void TryCom(object? target, string member, object[]? args)
    {
        if (target is null)
            return;
        try
        {
            target.GetType().InvokeMember(
                member,
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                target,
                args);
        }
        catch
        {
            /* ignore */
        }
    }
}
