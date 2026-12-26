using PitchDrop.Core.Models;
using PitchDrop.Desktop.ViewModels;
using PitchDrop.Desktop.Views.Pages;
using Wpf.Ui;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="IPlayerLauncher"/> que carga el archivo en <see cref="PlayerViewModel"/>
/// y navega a <see cref="PlayerPage"/>.
/// </summary>
public sealed class PlayerLauncher(PlayerViewModel playerViewModel, INavigationService navigationService)
    : IPlayerLauncher
{
    private readonly PlayerViewModel _playerViewModel = playerViewModel ?? throw new ArgumentNullException(nameof(playerViewModel));
    private readonly INavigationService _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));

    /// <inheritdoc />
    public void LoadTrack(string filePath, bool autoPlay = false, Track? track = null)
    {
        _playerViewModel.LoadFile(filePath, autoPlay, track);
        _navigationService.Navigate(typeof(PlayerPage));
    }

    /// <inheritdoc />
    public void UnloadIfCurrent(int trackId)
    {
        _playerViewModel.UnloadIfCurrent(trackId);
    }

    /// <inheritdoc />
    public void TogglePlayPause()
    {
        if (_playerViewModel.TogglePlayPauseCommand.CanExecute(null))
        {
            _playerViewModel.TogglePlayPauseCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        if (_playerViewModel.StopCommand.CanExecute(null))
        {
            _playerViewModel.StopCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void SeekRelative(TimeSpan delta)
    {
        _playerViewModel.SeekRelative(delta);
    }

    /// <inheritdoc />
    public void SeekToPercent(double ratio)
    {
        _playerViewModel.SeekToPercent(ratio);
    }

    /// <inheritdoc />
    public void AdjustVolume(double deltaPercent)
    {
        _playerViewModel.AdjustVolume(deltaPercent);
    }

    /// <inheritdoc />
    public void ToggleMute()
    {
        _playerViewModel.ToggleMute();
    }

    /// <inheritdoc />
    public void AdjustTempo(double deltaPercent)
    {
        _playerViewModel.AdjustTempo(deltaPercent);
    }

    /// <inheritdoc />
    public void NextTrack()
    {
        if (_playerViewModel.NextTrackCommand.CanExecute(null))
        {
            _playerViewModel.NextTrackCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void PreviousTrack()
    {
        if (_playerViewModel.PreviousTrackCommand.CanExecute(null))
        {
            _playerViewModel.PreviousTrackCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void AdjustPitch(double deltaSemitones)
    {
        _playerViewModel.AdjustPitch(deltaSemitones);
    }

    /// <inheritdoc />
    public void SetLoopA()
    {
        if (_playerViewModel.SetLoopACommand.CanExecute(null))
        {
            _playerViewModel.SetLoopACommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void SetLoopB()
    {
        if (_playerViewModel.SetLoopBCommand.CanExecute(null))
        {
            _playerViewModel.SetLoopBCommand.Execute(null);
        }
    }

    /// <inheritdoc />
    public void OpenPlayer()
    {
        _navigationService.Navigate(typeof(PlayerPage));
    }

    /// <inheritdoc />
    public void PlayQueue(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        _playerViewModel.PlayQueue(tracks, startIndex);
        _navigationService.Navigate(typeof(PlayerPage));
    }
}
