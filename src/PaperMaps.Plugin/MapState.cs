namespace PaperMaps;

public enum MapSize
{
    Closed,
    Side,
    Full,
}

/// <summary>
/// One tap opens or closes the map at once. A second tap soon after it makes the map fill the screen, or small again if it did.
/// So the first tap never has to wait for a possible second one.
/// </summary>
public sealed class MapState(float doubleTap = 0.35f)
{
    private float _lastTap = float.NegativeInfinity;
    private MapSize _beforeTap;

    public MapSize Size { get; private set; }

    public void Tap(float now)
    {
        if (now - _lastTap <= doubleTap)
        {
            Size = _beforeTap == MapSize.Full ? MapSize.Side : MapSize.Full;
            _lastTap = float.NegativeInfinity;
            return;
        }

        _beforeTap = Size;
        _lastTap = now;
        Size = Size == MapSize.Closed ? MapSize.Side : MapSize.Closed;
    }

    public void Close()
    {
        Size = MapSize.Closed;
        _lastTap = float.NegativeInfinity;
    }
}
