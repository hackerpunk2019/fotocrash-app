using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;

namespace FotoCrash.App.ViewModels;

public partial class PhotoItemViewModel : ObservableObject
{
    public string Id { get; }

    /// <summary>Richiesta di ricaricare la mappa quando cambia il livello Google.</summary>
    /// <remarks>Non chiamare MapLayerChanged: confligge col partial OnMapLayerChanged di ObservableProperty.</remarks>
    public event Action<PhotoItemViewModel>? SatelliteLayerReloadRequested;

    [ObservableProperty] private string _fileName = string.Empty;
    [ObservableProperty] private string _fullPath = string.Empty;
    [ObservableProperty] private string _tipo = PhotoTipoOpzioni.PanoramicaMarcia;
    [ObservableProperty] private string _descrizione = string.Empty;
    [ObservableProperty] private int _rotationDegrees;
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private BitmapSource? _preview;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private IReadOnlyList<string> _tipoOptions = PhotoTipoOpzioni.Sinistri;
    [ObservableProperty] private bool _isSatelliteMap;
    [ObservableProperty] private string _mapLayer = GoogleMapLayer.Satellite;
    [ObservableProperty] private double? _mapLat;
    [ObservableProperty] private double? _mapLon;

    /// <summary>Opzioni ComboBox livelli Google (lyrs).</summary>
    public IReadOnlyList<GoogleMapLayer> MapLayerOptions => GoogleMapLayer.All;

    public int DisplayNumber => SortIndex + 1;

    partial void OnSortIndexChanged(int value) => OnPropertyChanged(nameof(DisplayNumber));

    public PhotoItemViewModel(
        string id,
        string fullPath,
        string descrizione = "",
        int rotation = 0,
        int sortIndex = 0,
        string? tipo = null,
        DocumentKind kind = DocumentKind.Descrittivo,
        bool isSatelliteMap = false,
        string? mapLayer = null,
        double? mapLat = null,
        double? mapLon = null)
    {
        Id = id;
        FullPath = fullPath;
        FileName = Path.GetFileName(fullPath);
        TipoOptions = PhotoTipoOpzioni.ForKind(kind);
        IsSatelliteMap = isSatelliteMap
                         || string.Equals(tipo, PhotoTipoOpzioni.PanoramicaSatellitare, StringComparison.OrdinalIgnoreCase);
        if (IsSatelliteMap)
        {
            Tipo = PhotoTipoOpzioni.PanoramicaSatellitare;
            // Campo diretto: evita OnMapLayerChanged in costruzione (ancora senza subscriber/coord).
            _mapLayer = GoogleMapLayer.Normalize(mapLayer);
            _mapLat = mapLat;
            _mapLon = mapLon;
        }
        else
        {
            Tipo = string.IsNullOrWhiteSpace(tipo)
                ? PhotoTipoOpzioni.DefaultForKind(kind)
                : tipo.Trim();
            if (string.Equals(Tipo, PhotoTipoOpzioni.PanoramicaSatellitare, StringComparison.OrdinalIgnoreCase))
                Tipo = PhotoTipoOpzioni.DefaultForKind(kind);
        }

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
        if (IsSatelliteMap)
        {
            Tipo = PhotoTipoOpzioni.PanoramicaSatellitare;
            return;
        }

        if (!TipoOptions.Contains(Tipo, StringComparer.OrdinalIgnoreCase))
            Tipo = PhotoTipoOpzioni.DefaultForKind(kind);
    }

    public PhotoItemData ToData() => new()
    {
        Id = Id,
        FileName = FileName,
        Tipo = IsSatelliteMap ? PhotoTipoOpzioni.PanoramicaSatellitare : Tipo,
        Descrizione = Descrizione,
        RotationDegrees = RotationDegrees,
        SortIndex = SortIndex,
        IsSatelliteMap = IsSatelliteMap,
        MapLayer = GoogleMapLayer.Normalize(MapLayer),
        MapLat = MapLat,
        MapLon = MapLon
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

    public void ReplaceImageFile(string newPath)
    {
        FullPath = newPath;
        FileName = Path.GetFileName(newPath);
        RefreshPreview();
    }

    partial void OnDescrizioneChanged(string value) { }
    partial void OnTipoChanged(string value) { }

    partial void OnMapLayerChanged(string value)
    {
        if (!IsSatelliteMap)
            return;
        // Solo se abbiamo le coordinate: altrimenti non possiamo riscaricare i tile.
        if (MapLat is null || MapLon is null)
            return;
        SatelliteLayerReloadRequested?.Invoke(this);
    }
}
