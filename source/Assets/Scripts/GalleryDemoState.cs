// UI-independent state so gesture behavior can be checked without a headset.
public sealed class GalleryDemoState
{
    public enum Screen { Welcome, Gallery, Detail }
    public Screen CurrentScreen { get; private set; }
    public int Artwork { get; private set; }
    public readonly int[] Reactions = new int[3];

    public bool Apply(string action)
    {
        if (action == "START" && CurrentScreen == Screen.Welcome)
        { CurrentScreen = Screen.Gallery; return true; }
        if (action == "BACK" && CurrentScreen == Screen.Detail)
        { CurrentScreen = Screen.Gallery; return true; }
        if (CurrentScreen == Screen.Welcome) return false;
        switch (action)
        {
            case "OPEN": CurrentScreen = Screen.Detail; return true;
            case "NEXT": Artwork = (Artwork + 1) % 3; return true;
            case "PREVIOUS": Artwork = (Artwork + 2) % 3; return true;
            case "LIKE":
                if (Reactions[Artwork] == 1) return false;
                Reactions[Artwork] = 1; return true;
            case "DISLIKE":
                if (Reactions[Artwork] == -1) return false;
                Reactions[Artwork] = -1; return true;
            default: return false;
        }
    }
}
