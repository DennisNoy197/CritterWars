using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CritterWars.Rendering3D;

namespace CritterWars.Views;

public partial class MainWindow
{
    private readonly ArenaRenderer eyeRenderer = new();
    private WriteableBitmap? leftBitmap, rightBitmap;
    private (int Episode, int Animal, EyeSettings Options)? eyeSubject;
    private long eyeTick = -1, eyeGeneration, lastEyeStart;
    private bool renderingEyes, eyesClosed;
    private Task eyeUpdate = Task.CompletedTask;
    private void ClearEyeImages()
    {
        LeftImage.Source = RightImage.Source = null;
        leftBitmap?.Dispose(); rightBitmap?.Dispose(); leftBitmap = rightBitmap = null;
        eyeTick = -1; eyeGeneration++; EyeStamp.Text = "";
    }
    private void CloseEyes() { eyesClosed = true; ClearEyeImages(); }
    private EyeSettings CameraSettings()
    {
        int width = EyeResolution.SelectedIndex switch { 0 => 160, 2 => 640, _ => 320 };
        return new(width, width*3/4, (float)(EyeFov.Value??90), (int)(EyeRate.Value??10),
            (float)(EyeSeparation.Value??.122m), (float)(EyeForward.Value??.397m),
            (float)(EyeHeight.Value??.185m), (float)(EyePitch.Value??8));
    }
    private void UpdateEyes()
    {
        var scene = ArenaControl.Snapshot;
        EyePanel.IsVisible = EyeToggle.IsVisible && EyeToggle.IsChecked == true;
        if (!EyePanel.IsVisible || scene == null)
        {
            if (eyeSubject.HasValue) { ClearEyeImages(); eyeSubject = null; }
            return;
        }
        var settings = scene.Animals[scene.Selected].Optics;
        var subject = (scene.Episode, scene.Selected, settings);
        bool changed = eyeSubject != subject;
        if (changed) { ClearEyeImages(); eyeSubject = subject; }
        if (renderingEyes || eyeTick == scene.Tick || eyesClosed) return;
        if (!paused && !changed && Stopwatch.GetElapsedTime(lastEyeStart).TotalSeconds < 1d/settings.PairsPerSecond) return;
        lastEyeStart = Stopwatch.GetTimestamp();
        eyeUpdate = DrawEyes(scene, settings, eyeGeneration);
    }
    private async Task DrawEyes(SceneSnapshot scene, EyeSettings settings, long generation)
    {
        renderingEyes = true;
        try
        {
            var pair = await Task.Run(()=>eyeRenderer.RenderEyes(scene, settings));
            if (eyesClosed || generation != eyeGeneration || EyeToggle.IsChecked != true ||
                (paused && ArenaControl.Snapshot?.Tick != pair.Tick)) return;
            CopyEye(ref leftBitmap, pair.Left); CopyEye(ref rightBitmap, pair.Right);
            LeftImage.Source = leftBitmap; RightImage.Source = rightBitmap;
            LeftImage.InvalidateVisual(); RightImage.InvalidateVisual();
            eyeTick = pair.Tick;
            EyeStamp.Text = $"Tier {pair.Animal+1} · Episode {pair.Episode} · Tick {pair.Tick}";
        }
        finally { renderingEyes = false; }
    }
    private static void CopyEye(ref WriteableBitmap? bitmap, FrameBuffer frame)
    {
        var size = new PixelSize(frame.Width,frame.Height);
        if (bitmap == null || bitmap.PixelSize != size)
        {
            bitmap?.Dispose();
            bitmap = new(size,new(96,96),PixelFormat.Bgra8888,AlphaFormat.Opaque);
        }
        using var buffer = bitmap.Lock();
        for (int y=0; y<frame.Height; y++)
            Marshal.Copy(frame.Pixels,y*frame.Width,buffer.Address+y*buffer.RowBytes,frame.Width);
    }
}
