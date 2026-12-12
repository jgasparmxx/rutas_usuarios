using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels;

public partial class PuntoRutaItem : ObservableObject
{
    public PuntoRuta Punto { get; }

    [ObservableProperty]
    private Bitmap? _fotoBitmap;

    [ObservableProperty]
    private bool _isLoadingPhoto;

    [ObservableProperty]
    private bool _isSavingCloud;

    [ObservableProperty]
    private int _pendingRotationDegrees;

    [ObservableProperty]
    private bool _hasPendingDescriptionChange;

    private byte[]? _workingPhotoBytes;
    public byte[]? WorkingPhotoBytes => _workingPhotoBytes;

    public int Indice { get; }
    public int Index => Indice;
    public bool CanEditAsOwner { get; }

    public string Nombre => string.IsNullOrWhiteSpace(Punto.Descripcion) ? $"Punto #{Indice}" : Punto.Descripcion;
    public string Descripcion => string.IsNullOrWhiteSpace(Punto.Descripcion) ? $"Punto de Control #{Indice}" : Punto.Descripcion;

    public string DescripcionEditable
    {
        get => Punto.Descripcion ?? string.Empty;
        set
        {
            if (!CanEditAsOwner) return;
            string next = value ?? string.Empty;
            if (!string.Equals(Punto.Descripcion, next, StringComparison.Ordinal))
            {
                Punto.Descripcion = next;
                HasPendingDescriptionChange = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Descripcion));
                OnPropertyChanged(nameof(Nombre));
                OnPropertyChanged(nameof(HasPendingCloudChanges));
            }
        }
    }

    public string CoordenadasTexto => Punto.CoordenadasTexto;
    public string CoordenadasFormateadas => $"Lat: {Latitud:F3}, Lon: {Longitud:F3}";
    public string AltitudM => $"{Latitud:F3}, {Longitud:F3}";
    public int Estado => Punto.Estado;
    public string TipoPuntoBadge => Punto.TipoPuntoBadge;
    public string TipoPuntoNombre => Punto.TipoPuntoNombre;
    public string TipoPuntoColor => Punto.TipoPuntoColor;
    public string TipoPuntoFondo => Punto.TipoPuntoFondo;
    public IReadOnlyList<PuntoTipoOption> AvailableTiposPunto => PuntoRuta.CatalogoTipos;

    public PuntoTipoOption? SelectedTipoPunto
    {
        get => PuntoRuta.CatalogoTipos.FirstOrDefault(t => t.Codigo == Punto.Estado) ?? PuntoRuta.CatalogoTipos[0];
        set
        {
            if (!CanEditAsOwner || value == null) return;
            if (Punto.Estado != value.Codigo)
            {
                Punto.Estado = value.Codigo;
                HasPendingDescriptionChange = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Estado));
                OnPropertyChanged(nameof(TipoPuntoBadge));
                OnPropertyChanged(nameof(TipoPuntoNombre));
                OnPropertyChanged(nameof(TipoPuntoColor));
                OnPropertyChanged(nameof(TipoPuntoFondo));
                OnPropertyChanged(nameof(HasPendingCloudChanges));
            }
        }
    }
    public bool TieneConectividad => Punto.TieneConectividad;
    public string ConectividadPctFormateada => TieneConectividad ? "📶 Con señal" : "📵 Sin señal";
    public bool TieneFoto => Punto.TieneFoto;
    public bool HasFoto => TieneFoto;
    public bool CanRotatePhoto => CanEditAsOwner && HasFoto;
    public bool HasPendingPhotoRotation => PendingRotationDegrees != 0 && _workingPhotoBytes != null;
    public bool HasPendingCloudChanges => HasPendingDescriptionChange || HasPendingPhotoRotation;
    public string PendingRotationBadge => HasPendingPhotoRotation ? $"↻ Rotada {PendingRotationDegrees}° (sin subir)" : string.Empty;
    public string? FotoPath => Punto.FotoPath;
    public double Latitud => Punto.Latitud;
    public double Longitud => Punto.Longitud;

    private readonly Action<PuntoRutaItem>? _onOpenPhoto;
    private readonly Action<PuntoRutaItem>? _onRemovePhoto;
    private readonly Action<PuntoRutaItem>? _onFocusMap;
    private readonly Action<PuntoRutaItem>? _onDeletePunto;
    private readonly Func<PuntoRutaItem, Task>? _onSavePuntoToCloud;

    public PuntoRutaItem(
        PuntoRuta punto,
        int indice,
        Action<PuntoRutaItem>? onOpenPhoto = null,
        Action<PuntoRutaItem>? onRemovePhoto = null,
        Action<PuntoRutaItem>? onFocusMap = null,
        Action<PuntoRutaItem>? onDeletePunto = null,
        bool canEditAsOwner = false,
        Func<PuntoRutaItem, Task>? onSavePuntoToCloud = null)
    {
        Punto = punto;
        Indice = indice;
        CanEditAsOwner = canEditAsOwner;
        _onOpenPhoto = onOpenPhoto;
        _onRemovePhoto = onRemovePhoto;
        _onFocusMap = onFocusMap;
        _onDeletePunto = onDeletePunto;
        _onSavePuntoToCloud = onSavePuntoToCloud;

        if (TieneFoto)
        {
            _ = LoadPhotoAsync();
        }
    }

    partial void OnPendingRotationDegreesChanged(int value)
    {
        OnPropertyChanged(nameof(HasPendingPhotoRotation));
        OnPropertyChanged(nameof(HasPendingCloudChanges));
        OnPropertyChanged(nameof(PendingRotationBadge));
    }

    partial void OnHasPendingDescriptionChangeChanged(bool value)
    {
        OnPropertyChanged(nameof(HasPendingCloudChanges));
    }

    [RelayCommand]
    private void VerEnMapa()
    {
        _onFocusMap?.Invoke(this);
    }

    [RelayCommand]
    private void VerFoto()
    {
        _onOpenPhoto?.Invoke(this);
    }

    [RelayCommand]
    private void BloquearFoto()
    {
        _onRemovePhoto?.Invoke(this);
    }

    [RelayCommand]
    private void EliminarPunto()
    {
        _onDeletePunto?.Invoke(this);
    }

    [RelayCommand]
    private async Task RotateLeftAsync()
    {
        await RotatePhotoByAsync(-90);
    }

    [RelayCommand]
    private async Task RotateRightAsync()
    {
        await RotatePhotoByAsync(90);
    }

    [RelayCommand]
    private async Task SavePuntoToCloudAsync()
    {
        if (!CanEditAsOwner || _onSavePuntoToCloud == null || IsSavingCloud)
            return;

        IsSavingCloud = true;
        try
        {
            await _onSavePuntoToCloud(this);
        }
        finally
        {
            IsSavingCloud = false;
        }
    }

    public async Task<bool> RotatePhotoByAsync(int deltaDegrees)
    {
        if (!CanEditAsOwner || !HasFoto || IsLoadingPhoto)
            return false;

        IsLoadingPhoto = true;
        try
        {
            byte[]? sourceBytes = _workingPhotoBytes ?? await ImageLoaderService.LoadImageBytesAsync(FotoPath);
            if (sourceBytes == null || sourceBytes.Length == 0)
                return false;

            byte[]? rotatedBytes = await Task.Run(() => ImageGeneratorService.RotateImageBytes(sourceBytes, deltaDegrees));
            if (rotatedBytes == null || rotatedBytes.Length == 0)
                return false;

            _workingPhotoBytes = rotatedBytes;
            using (var ms = new MemoryStream(rotatedBytes))
            {
                FotoBitmap = new Bitmap(ms);
            }

            PendingRotationDegrees = ((PendingRotationDegrees + deltaDegrees) % 360 + 360) % 360;
            NotifyFotoChanged();
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[PuntoRutaItem] Error rotating photo: {ex.Message}");
            return false;
        }
        finally
        {
            IsLoadingPhoto = false;
        }
    }

    public void MarkCloudSynced(string? newFotoPath = null, Bitmap? newBitmap = null, byte[]? newBytes = null)
    {
        if (!string.IsNullOrWhiteSpace(newFotoPath))
        {
            Punto.FotoPath = newFotoPath;
        }
        if (newBitmap != null)
        {
            FotoBitmap = newBitmap;
        }
        if (!string.IsNullOrWhiteSpace(Punto.FotoPath) && FotoBitmap != null && newBytes != null)
        {
            ImageLoaderService.CacheImage(Punto.FotoPath, FotoBitmap, newBytes);
        }

        _workingPhotoBytes = null;
        PendingRotationDegrees = 0;
        HasPendingDescriptionChange = false;
        NotifyFotoChanged();
        OnPropertyChanged(nameof(DescripcionEditable));
        OnPropertyChanged(nameof(Descripcion));
        OnPropertyChanged(nameof(Nombre));
        OnPropertyChanged(nameof(HasPendingCloudChanges));
    }

    public void NotifyFotoChanged()
    {
        OnPropertyChanged(nameof(TieneFoto));
        OnPropertyChanged(nameof(HasFoto));
        OnPropertyChanged(nameof(CanRotatePhoto));
        OnPropertyChanged(nameof(FotoPath));
        OnPropertyChanged(nameof(FotoBitmap));
        OnPropertyChanged(nameof(HasPendingPhotoRotation));
        OnPropertyChanged(nameof(HasPendingCloudChanges));
        OnPropertyChanged(nameof(PendingRotationBadge));
    }

    public async Task LoadPhotoAsync()
    {
        if (!TieneFoto || FotoBitmap != null || IsLoadingPhoto) return;

        IsLoadingPhoto = true;
        try
        {
            FotoBitmap = await ImageLoaderService.LoadImageAsync(FotoPath);
        }
        finally
        {
            IsLoadingPhoto = false;
        }
    }
}
