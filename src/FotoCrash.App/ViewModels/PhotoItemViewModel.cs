using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;

namespace FotoCrash.App.ViewModels;

public partial class PhotoItemViewModel : ObservableObject
{
    public string Id { get; }

    [ObservableProperty] private string _fileName = string.Empty;
    [ObservableProperty] private string _fullPath = string.Empty;
    [ObservableProperty] private string _tipo = PhotoTipoOpzioni.PanoramicaMarcia;
    [ObservableProperty] private string _descrizione = string.Empty;
    [ObservableProperty] private int _rotationDegrees;
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private BitmapSource? _preview;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private IReadOnlyList<string> _tipoOptions = PhotoTipoOpzioni.Sinistri;

    public int DisplayNumber => SortIndex + 1;

    partial void OnSortIndexChanged(int value) => OnPropertyChanged(nameof(DisplayNumber));

    public PhotoItemViewModel(
        string id,
        string fullPath,
        string descrizione = "",
        int rotation = 0,
        int sortIndex = 0,
        string? tipo = null,
        DocumentKind kind = DocumentKind.Descrittivo)
    {
        Id = id;
        FullPath = fullPath;
        FileName = Path.GetFileName(fullPath);
        TipoOptions = PhotoTipoOpzioni.ForKind(kind);
        Tipo = string.IsNullOrWhiteSpace(tipo)
            ? PhotoTipoOpzioni.DefaultForKind(kind)
            : tipo.Trim();
        Descrizione = descrizione;
        RotationDegrees = rotation;
        SortIndex = sortIndex;
        RefreshPreview();
    }

    public static PhotoItemViewModel FromFile(string path, int sortIndex, DocumentKind kind = DocumentKind.Descrittivo)
        => new(Guid.NewGuid().ToString("N"), path, sortIndex: sortIndex, kind: kind);

    public void ApplyKindOptions(DocumentKind kind)
    {
        TipoOptions = PhotoTipoOpzioni.ForKind(kind);
        if (!TipoOptions.Contains(Tipo, StringComparer.OrdinalIgnoreCase))
            Tipo = PhotoTipoOpzioni.DefaultForKind(kind);
    }

    public PhotoItemData ToData() => new()
    {
        Id = Id,
        FileName = FileName,
        Tipo = Tipo,
        Descrizione = Descrizione,
        RotationDegrees = RotationDegrees,
        SortIndex = SortIndex
    };

    public void RotateClockwise()
    {
        RotationDegrees = ImageHelper.Normalize(RotationDegrees + 90);
        RefreshPreview();
    }

    public void RefreshPreview()
    {
        if (!File.Exists(FullPath))
        {
            Preview = null;
            return;
        }

        var source = ImageHelper.LoadBitmap(FullPath, decodePixelWidth: 480);
        Preview = ImageHelper.ApplyRotation(source, RotationDegrees);
    }

    partial void OnDescrizioneChanged(string value) { }
    partial void OnTipoChanged(string value) { }
}
