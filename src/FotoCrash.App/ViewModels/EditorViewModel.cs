using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using Microsoft.Win32;

namespace FotoCrash.App.ViewModels;

public partial class EditorViewModel : ObservableObject
{
    private readonly ProjectLibrary _library;
    private readonly SettingsStore _settingsStore;
    private readonly DocxGenerator _docxGenerator;
    private string? _tempExtractFolder;
    private bool _suppressDirty;

    public event Action? RequestGoHome;
    public event Action? RequestOpenSettings;

    [ObservableProperty] private string _projectName = "Nuovo progetto";
    [ObservableProperty] private string? _projectPath;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private DocumentKind _kind = DocumentKind.Descrittivo;
    [ObservableProperty] private string _oggetto = string.Empty;
    [ObservableProperty] private string _descrizione = string.Empty;
    [ObservableProperty] private string _luogo = string.Empty;
    [ObservableProperty] private DateTime _data = DateTime.Today;
    [ObservableProperty] private string _nrFascicolo = string.Empty;
    [ObservableProperty] private string _legenda = string.Empty;
    [ObservableProperty] private string _operante1 = string.Empty;
    [ObservableProperty] private string _operante2 = string.Empty;
    [ObservableProperty] private bool _usaComandante = true;
    [ObservableProperty] private bool _inserisciVerbale;
    [ObservableProperty] private VerbaleTipo _verbaleTipo = VerbaleTipo.Individuazione;
    [ObservableProperty] private VerbaleOption? _selectedVerbaleOption;
    [ObservableProperty] private int _fotoPerPagina = 1;
    [ObservableProperty] private PhotoItemViewModel? _selectedPhoto;
    [ObservableProperty] private string _statusMessage = "Pronto";

    public ObservableCollection<PhotoItemViewModel> Photos { get; } = new();
    public int[] FotoPerPaginaOptions { get; } = [1, 2, 4];
    public IReadOnlyList<VerbaleOption> VerbaleOptions { get; } = VerbaleCatalog.Options;

    public bool IsDescrittivo => Kind == DocumentKind.Descrittivo;
    public bool IsIdentificativo => Kind == DocumentKind.Identificativo;
    public string WindowTitle =>
        $"{(IsDirty ? "* " : "")}{ProjectName} — FotoCrash";

    public EditorViewModel(ProjectLibrary library, SettingsStore settingsStore, DocxGenerator docxGenerator)
    {
        _library = library;
        _settingsStore = settingsStore;
        _docxGenerator = docxGenerator;
        Photos.CollectionChanged += PhotosOnCollectionChanged;
        _suppressDirty = true;
        SelectedVerbaleOption = VerbaleCatalog.Get(VerbaleTipo);
        _suppressDirty = false;
    }

    public void NewProject(DocumentKind kind = DocumentKind.Descrittivo)
    {
        CleanupTemp();
        var settings = _settingsStore.Load();
        _suppressDirty = true;
        ProjectPath = null;
        ProjectName = "Nuovo progetto";
        Kind = kind;
        Oggetto = string.Empty;
        Descrizione = string.Empty;
        Luogo = string.Empty;
        Data = DateTime.Today;
        NrFascicolo = string.Empty;
        Legenda = string.Empty;
        Operante1 = settings.Operante1;
        Operante2 = settings.Operante2;
        UsaComandante = true;
        InserisciVerbale = false;
        VerbaleTipo = VerbaleTipo.Individuazione;
        SelectedVerbaleOption = VerbaleCatalog.Get(VerbaleTipo);
        FotoPerPagina = 1;
        Photos.Clear();
        SelectedPhoto = null;
        _suppressDirty = false;
        IsDirty = false;
        StatusMessage = "Nuovo progetto (non ancora salvato in Projects)";
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(IsDescrittivo));
        OnPropertyChanged(nameof(IsIdentificativo));
    }

    public void OpenProject(string path)
    {
        CleanupTemp();
        var (data, map, temp) = _library.Open(path);
        _tempExtractFolder = temp;

        _suppressDirty = true;
        ProjectPath = path;
        ProjectName = data.Name;
        Kind = data.Kind;
        Oggetto = data.Oggetto;
        Descrizione = data.Descrizione;
        Luogo = data.Luogo;
        Data = data.Data;
        NrFascicolo = data.NrFascicolo;
        Legenda = data.Legenda;
        Operante1 = data.Operante1;
        Operante2 = data.Operante2;
        UsaComandante = data.UsaComandante;
        InserisciVerbale = data.InserisciVerbale;
        VerbaleTipo = data.VerbaleTipo;
        SelectedVerbaleOption = VerbaleCatalog.Get(VerbaleTipo);
        FotoPerPagina = data.Kind == DocumentKind.Identificativo ? 1 : data.FotoPerPagina;
        Photos.Clear();
        foreach (var p in data.Photos.OrderBy(x => x.SortIndex))
        {
            if (!map.TryGetValue(p.Id, out var filePath))
                continue;
            Photos.Add(new PhotoItemViewModel(p.Id, filePath, p.Descrizione, p.RotationDegrees, p.SortIndex));
        }

        SelectedPhoto = Photos.FirstOrDefault();
        _suppressDirty = false;
        IsDirty = false;
        StatusMessage = $"Aperto: {Path.GetFileName(path)}";
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(IsDescrittivo));
        OnPropertyChanged(nameof(IsIdentificativo));
    }

    [RelayCommand]
    private void GoHome()
    {
        if (!ConfirmDiscardIfDirty())
            return;
        RequestGoHome?.Invoke();
    }

    [RelayCommand]
    private void OpenSettings() => RequestOpenSettings?.Invoke();

    [RelayCommand]
    private void AddPhotos()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Aggiungi foto",
            Filter = "Immagini|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.webp|Tutti i file|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() != true)
            return;

        foreach (var file in dlg.FileNames)
            Photos.Add(PhotoItemViewModel.FromFile(file, Photos.Count));

        Reindex();
        SelectedPhoto ??= Photos.LastOrDefault();
        MarkDirty();
        StatusMessage = $"Aggiunte {dlg.FileNames.Length} foto";
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RemovePhoto()
    {
        if (SelectedPhoto is null)
            return;
        var idx = Photos.IndexOf(SelectedPhoto);
        Photos.Remove(SelectedPhoto);
        Reindex();
        SelectedPhoto = Photos.Count == 0 ? null : Photos[Math.Min(idx, Photos.Count - 1)];
        MarkDirty();
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void RemoveAllPhotos()
    {
        if (Photos.Count == 0)
            return;
        if (MessageBox.Show("Rimuovere tutte le foto?", "FotoCrash", MessageBoxButton.YesNo, MessageBoxImage.Question) !=
            MessageBoxResult.Yes)
            return;
        Photos.Clear();
        SelectedPhoto = null;
        MarkDirty();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RotatePhoto()
    {
        SelectedPhoto?.RotateClockwise();
        MarkDirty();
    }

    [RelayCommand]
    private void ShufflePhotos()
    {
        if (Photos.Count < 2)
            return;
        var rnd = new Random();
        var shuffled = Photos.OrderBy(_ => rnd.Next()).ToList();
        Photos.Clear();
        foreach (var p in shuffled)
            Photos.Add(p);
        Reindex();
        MarkDirty();
        StatusMessage = "Foto riordinate casualmente";
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(ProjectName) || ProjectName == "Nuovo progetto")
        {
            SaveAs();
            return;
        }

        Persist(ProjectName);
    }

    [RelayCommand]
    private void SaveAs()
    {
        var suggested = string.IsNullOrWhiteSpace(ProjectName) || ProjectName == "Nuovo progetto"
            ? (string.IsNullOrWhiteSpace(Oggetto) ? "progetto" : Oggetto)
            : ProjectName;

        var name = PromptName("Salva progetto in FotoCrash\\Projects", suggested);
        if (string.IsNullOrWhiteSpace(name))
            return;

        var safe = ProjectLibrary.Sanitize(name);
        if (_library.Exists(safe) &&
            !string.Equals(ProjectPath, _library.GetProjectPath(safe), StringComparison.OrdinalIgnoreCase))
        {
            if (MessageBox.Show(
                    $"Esiste già \"{safe}\". Sovrascrivere?",
                    "FotoCrash",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }

        ProjectName = safe;
        Persist(safe);
    }

    [RelayCommand]
    private void GenerateDocuments()
    {
        if (Photos.Count == 0)
        {
            MessageBox.Show("Aggiungi almeno una foto prima di generare.", "FotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            AppPaths.EnsureDirectories();
            var settings = _settingsStore.Load();
            _settingsStore.EnsureLogoAvailable(settings);
            var data = ToData();
            var photoTuples = Photos.Select(p => (p.ToData(), p.FullPath)).ToList();
            var projectOut = Path.Combine(AppPaths.OutputDirectory, ProjectLibrary.Sanitize(ProjectName));
            Directory.CreateDirectory(projectOut);
            var path = _docxGenerator.Generate(data, settings, photoTuples, projectOut);
            StatusMessage = $"Generato: {path}";
            MessageBox.Show($"Documento generato nella cartella Output:\n{path}", "FotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Errore generazione:\n{ex.Message}", "FotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    public bool ConfirmDiscardIfDirty()
    {
        if (!IsDirty)
            return true;

        var result = MessageBox.Show(
            "Ci sono modifiche non salvate. Vuoi salvarle?",
            "FotoCrash",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Cancel)
            return false;
        if (result == MessageBoxResult.Yes)
        {
            Save();
            return !IsDirty;
        }

        return true;
    }

    private void Persist(string projectName)
    {
        try
        {
            var data = ToData();
            data.Name = projectName;
            var map = Photos.ToDictionary(p => p.Id, p => p.FullPath);
            _library.Save(projectName, data, map);
            var path = _library.GetProjectPath(projectName);
            ProjectPath = path;
            ProjectName = projectName;
            IsDirty = false;
            StatusMessage = $"Salvato in Projects\\{Path.GetFileName(path)}";
            OnPropertyChanged(nameof(WindowTitle));
            OpenProject(path);
            StatusMessage = $"Salvato in Projects\\{Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Errore salvataggio:\n{ex.Message}", "FotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private FotoCrashProjectData ToData()
    {
        Reindex();
        return new FotoCrashProjectData
        {
            Name = ProjectName,
            Kind = Kind,
            Oggetto = Oggetto,
            Descrizione = Descrizione,
            Luogo = Luogo,
            Data = Data,
            NrFascicolo = NrFascicolo,
            Legenda = Legenda,
            Operante1 = Operante1,
            Operante2 = Operante2,
            UsaComandante = UsaComandante,
            InserisciVerbale = InserisciVerbale,
            VerbaleTipo = SelectedVerbaleOption?.Tipo ?? VerbaleTipo,
            FotoPerPagina = Kind == DocumentKind.Identificativo ? 1 : FotoPerPagina,
            Photos = Photos.Select(p => p.ToData()).ToList()
        };
    }

    private void Reindex()
    {
        for (var i = 0; i < Photos.Count; i++)
            Photos[i].SortIndex = i;
    }

    private bool HasSelection() => SelectedPhoto is not null;

    private void MarkDirty()
    {
        if (_suppressDirty)
            return;
        IsDirty = true;
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void PhotosOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (PhotoItemViewModel item in e.NewItems)
                item.PropertyChanged += PhotoPropertyChanged;
        }

        if (e.OldItems is not null)
        {
            foreach (PhotoItemViewModel item in e.OldItems)
                item.PropertyChanged -= PhotoPropertyChanged;
        }

        MarkDirty();
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
    }

    private void PhotoPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PhotoItemViewModel.Descrizione) or nameof(PhotoItemViewModel.RotationDegrees))
            MarkDirty();
    }

    partial void OnKindChanged(DocumentKind value)
    {
        OnPropertyChanged(nameof(IsDescrittivo));
        OnPropertyChanged(nameof(IsIdentificativo));
        if (value == DocumentKind.Identificativo)
            FotoPerPagina = 1;
        MarkDirty();
    }

    partial void OnProjectNameChanged(string value) => MarkDirty();
    partial void OnOggettoChanged(string value) => MarkDirty();
    partial void OnDescrizioneChanged(string value) => MarkDirty();
    partial void OnLuogoChanged(string value) => MarkDirty();
    partial void OnDataChanged(DateTime value) => MarkDirty();
    partial void OnNrFascicoloChanged(string value) => MarkDirty();
    partial void OnLegendaChanged(string value) => MarkDirty();
    partial void OnOperante1Changed(string value) => MarkDirty();
    partial void OnOperante2Changed(string value) => MarkDirty();
    partial void OnUsaComandanteChanged(bool value) => MarkDirty();
    partial void OnInserisciVerbaleChanged(bool value) => MarkDirty();
    partial void OnVerbaleTipoChanged(VerbaleTipo value)
    {
        if (SelectedVerbaleOption?.Tipo != value)
            SelectedVerbaleOption = VerbaleCatalog.Get(value);
        MarkDirty();
    }

    partial void OnSelectedVerbaleOptionChanged(VerbaleOption? value)
    {
        if (value is not null && VerbaleTipo != value.Tipo)
            VerbaleTipo = value.Tipo;
        MarkDirty();
    }

    partial void OnFotoPerPaginaChanged(int value) => MarkDirty();

    partial void OnSelectedPhotoChanged(PhotoItemViewModel? value)
    {
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
    }

    private static string? PromptName(string title, string current)
    {
        var win = new Window
        {
            Title = title,
            Width = 460,
            Height = 170,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Owner = Application.Current?.MainWindow
        };

        var label = new System.Windows.Controls.TextBlock
        {
            Text = "Nome progetto (salvato in cartella Projects)",
            Margin = new Thickness(16, 12, 16, 0)
        };
        var box = new System.Windows.Controls.TextBox
        {
            Text = current,
            Margin = new Thickness(16, 8, 16, 8)
        };
        var ok = new System.Windows.Controls.Button { Content = "Salva", Width = 90, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new System.Windows.Controls.Button { Content = "Annulla", Width = 90, IsCancel = true };
        string? result = null;
        ok.Click += (_, _) => { result = box.Text?.Trim(); win.DialogResult = true; win.Close(); };
        cancel.Click += (_, _) => { win.DialogResult = false; win.Close(); };
        var buttons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 8, 16, 16)
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new System.Windows.Controls.DockPanel();
        System.Windows.Controls.DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Bottom);
        System.Windows.Controls.DockPanel.SetDock(label, System.Windows.Controls.Dock.Top);
        panel.Children.Add(buttons);
        panel.Children.Add(label);
        panel.Children.Add(box);
        win.Content = panel;
        box.SelectAll();
        box.Focus();
        return win.ShowDialog() == true ? result : null;
    }

    private void CleanupTemp()
    {
        if (_tempExtractFolder is null)
            return;
        try
        {
            if (Directory.Exists(_tempExtractFolder))
                Directory.Delete(_tempExtractFolder, true);
        }
        catch
        {
            /* ignore */
        }

        _tempExtractFolder = null;
    }
}
