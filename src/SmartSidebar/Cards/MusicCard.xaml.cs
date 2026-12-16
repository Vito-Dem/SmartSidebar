using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Il brano in riproduzione in qualsiasi lettore che si mostra nei controlli multimediali di Windows.</summary>
public partial class MusicCard : CardBase
{
    static DateTime? _lastPlayed;
    byte[]? _cover;

    public MusicCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(2), Music.Read, Render);
    }

    void Render(NowPlaying m)
    {
        if (m.State == "playing") _lastPlayed = DateTime.Now;
        Useful = Smart.IsMusicOn(m.State, _lastPlayed, DateTime.Now);
        var on = m.State != "closed";
        Title.Text = on ? (m.Title.Length > 0 ? m.Title : "Senza titolo") : "Niente in riproduzione";
        Artist.Text = on ? m.Artist : "Apri Spotify, YouTube o un altro lettore";
        Extra = on ? m.App + (m.State == "paused" ? " · in pausa" : "") : "";
        Play.Content = m.State == "playing" ? "" : "";
        // la copertina spesso arriva qualche secondo dopo il titolo: conta l'immagine, non il brano
        if (_cover == m.Cover || (_cover != null && m.Cover != null && _cover.AsSpan().SequenceEqual(m.Cover))) return;
        _cover = m.Cover;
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
