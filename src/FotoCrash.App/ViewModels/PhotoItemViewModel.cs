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
    [ObservableProperty] private string _descrizione = string.Empty;
    [ObservableProperty] private int _rotationDegrees;
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private BitmapSource? _preview;
    [ObservableProperty] private bool _isSelected;

    public int DisplayNumber => SortIndex + 1;

    partial void OnSortIndexChanged(int value) => OnPropertyChanged(nameof(DisplayNumber));

    public PhotoItemViewModel(string id, string fullPath, string descrizione = "", int rotation = 0, int sortIndex = 0)
    {
        Id = id;
        FullPath = fullPath;
        FileName = Path.GetFileName(fullPath);
        Descrizione = descrizione;
        RotationDegrees = rotation;
        SortIndex = sortIndex;
        RefreshPreview();
    }

    public static PhotoItemViewModel FromFile(string path, int sortIndex)
        => new(Guid.NewGuid().ToString("N"), path, sortIndex: sortIndex);

    public PhotoItemData ToData() => new()
    {
        Id = Id,
        FileName = FileName,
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
}
