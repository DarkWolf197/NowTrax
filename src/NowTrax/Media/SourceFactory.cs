namespace NowTrax
{
    public partial class App
    {
        static ITrackSource CreateSource(Settings settings) => new MediaWatcher(settings);
    }
}
