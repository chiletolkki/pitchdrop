using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;

namespace PitchDrop.Core.Services;

/// <summary>
/// Implementación en memoria de <see cref="IPlaybackQueueService"/> segura para hilos.
/// </summary>
public sealed class PlaybackQueueService : IPlaybackQueueService
{
    private readonly object _lock = new();
    private readonly List<Track> _items = [];
    private int _currentIndex = -1;

    /// <inheritdoc />
    public IReadOnlyList<Track> Items
    {
        get
        {
            lock (_lock)
            {
                return _items.ToList();
            }
        }
    }

    /// <inheritdoc />
    public int CurrentIndex
    {
        get
        {
            lock (_lock)
            {
                return _currentIndex;
            }
        }
    }

    /// <inheritdoc />
    public Track? CurrentTrack
    {
        get
        {
            lock (_lock)
            {
                return _currentIndex >= 0 && _currentIndex < _items.Count
                    ? _items[_currentIndex]
                    : null;
            }
        }
    }

    /// <inheritdoc />
    public bool HasNext
    {
        get
        {
            lock (_lock)
            {
                return _currentIndex >= 0 && _currentIndex + 1 < _items.Count;
            }
        }
    }

    /// <inheritdoc />
    public bool HasPrevious
    {
        get
        {
            lock (_lock)
            {
                return _currentIndex > 0 && _items.Count > 0;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler? QueueChanged;

    /// <inheritdoc />
    public void SetQueue(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        lock (_lock)
        {
            _items.Clear();
            _items.AddRange(tracks);
            _currentIndex = _items.Count == 0
                ? -1
                : Math.Clamp(startIndex, 0, _items.Count - 1);
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_lock)
        {
            if (_items.Count == 0 && _currentIndex == -1)
            {
                return;
            }

            _items.Clear();
            _currentIndex = -1;
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public Track? MoveNext()
    {
        Track? next = null;
        lock (_lock)
        {
            if (_currentIndex >= 0 && _currentIndex + 1 < _items.Count)
            {
                _currentIndex++;
                next = _items[_currentIndex];
            }
        }

        if (next is not null)
        {
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        return next;
    }

    /// <inheritdoc />
    public Track? MovePrevious()
    {
        Track? previous = null;
        lock (_lock)
        {
            if (_currentIndex > 0 && _items.Count > 0)
            {
                _currentIndex--;
                previous = _items[_currentIndex];
            }
        }

        if (previous is not null)
        {
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        return previous;
    }

    /// <inheritdoc />
    public void RemoveTrack(int trackId)
    {
        bool changed = false;
        lock (_lock)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i].Id == trackId)
                {
                    _items.RemoveAt(i);
                    changed = true;
                    if (i < _currentIndex)
                    {
                        _currentIndex--;
                    }
                    else if (i == _currentIndex && _currentIndex >= _items.Count)
                    {
                        _currentIndex = _items.Count - 1;
                    }
                }
            }

            if (_items.Count == 0)
            {
                _currentIndex = -1;
            }
        }

        if (changed)
        {
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
