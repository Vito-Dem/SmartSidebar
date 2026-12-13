using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Il brano in riproduzione in qualsiasi lettore che si mostra nei controlli multimediali di Windows.</summary>
public partial class MusicCard : CardBase
{
    string _coverKey = "";

    public MusicCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(2), Music.Read, Render);
    }

    void Render(NowPlaying m)
    {
        var on = m.State != "closed";
        Title.Text = on ? (m.Title.Length > 0 ? m.Title : "Senza titolo") : "Niente in riproduzione";
        Artist.Text = on ? m.Artist : "Apri Spotify, YouTube o un altro lettore";
        Extra = on ? m.App + (m.State == "paused" ? " · in pausa" : "") : "";
        Play.Content = m.State == "playing" ? "" : "";
        var key = m.Title + m.Artist;
        if (key == _coverKey) return;
        _coverKey = key;
        Cover.ImageSource = m.Cover == null ? null : Load(m.Cover);
    }

    static BitmapImage? Load(byte[] data)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(data);
            img.DecodePixelWidth = 112;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception e) { Store.Log("copertina: " + e.Message); return null; }
    }

    // dopo un comando si rilegge subito, senza aspettare il prossimo giro
    async Task Do(Func<Task> act)
    {
        try { await act(); await Task.Delay(300); Render(await Music.Read()); }
        catch (Exception e) { Store.Log("musica: " + e.Message); }
    }

    void Prev_Click(object sender, RoutedEventArgs e) => _ = Do(Music.Previous);
    void Play_Click(object sender, RoutedEventArgs e) => _ = Do(Music.PlayPause);
    void Next_Click(object sender, RoutedEventArgs e) => _ = Do(Music.Next);
}
