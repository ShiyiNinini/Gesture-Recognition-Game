using System.Collections.Generic;

// Shared selection and favorites survive transitions between the two gallery views.
public sealed class GallerySpatialState
{
    public enum Section { Home, Favorites, Info, Search }
    public int Index { get; private set; }
    public bool Immersive { get; private set; }
    public Section CurrentSection { get; private set; }
    public readonly HashSet<int> Favorites = new HashSet<int>();
    private readonly int count;
    public GallerySpatialState(int artworkCount) { count=artworkCount; }
    public bool Select(int index) { if(index<0||index>=count)return false;Index=index;return true; }
    public bool Move(int direction)
    {
        if(count==0)return false;
        for(int i=1;i<=count;i++)
        {
            int candidate=(Index+direction*i%count+count)%count;
            if(CurrentSection!=Section.Favorites||Favorites.Contains(candidate)){Index=candidate;return true;}
        }
        return false;
    }
    public void Enter() { if(CurrentSection==Section.Favorites&&Favorites.Count==0)CurrentSection=Section.Home;Immersive=true; }
    public void Back() { Immersive=false;if(CurrentSection==Section.Info||CurrentSection==Section.Search)CurrentSection=Section.Home; }
    public void Navigate(Section section)
    {
        Immersive=false;CurrentSection=section;
        if(section==Section.Favorites&&!Favorites.Contains(Index))
            for(int i=0;i<count;i++)if(Favorites.Contains(i)){Index=i;break;}
    }
    public void Like(bool value)
    {
        if(value)Favorites.Add(Index);
        else { Favorites.Remove(Index);if(CurrentSection==Section.Favorites&&Favorites.Count>0&&!Favorites.Contains(Index))Move(1); }
    }
    public void ToggleFavorite() { Like(!Favorites.Contains(Index)); }
}
