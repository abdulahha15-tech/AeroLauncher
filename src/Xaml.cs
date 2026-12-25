using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueLauncher
{
    public static class Xaml
    {
        public static Control LoadAsset(string xamlFile, object dataContext)
        {
            string path = Path.Combine(AppPaths.AssetsDirectory, "UI", xamlFile);
            string text = File.ReadAllText(path, System.Text.Encoding.UTF8);
            using (MemoryStream ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)))
            {
                Control c = (Control)System.Windows.Markup.XamlReader.Load(ms);
                c.DataContext = dataContext;
                return c;
            }
        }
    }

    public static class SkinHelper
    {
        public static void SetSkinImage(this MainViewModel vm, BitmapSource source, string key)
        {
            if (source == null)
            {
                vm.SkinPreview = null;
                vm.SkinFace = null;
                vm.SkinCaption = "Стандартный вид";
                vm.SkinSub = "Предпросмотр скина в лаунчере";
                return;
            }
            vm.SkinPreview = source;
            // Голова скина Minecraft — квадрат 8×8 в точке (8,8). Для картинок меньше 16 px кроп невозможен (ArgumentOutOfRangeException).
            if (source.PixelWidth >= 16 && source.PixelHeight >= 16)
            {
                try { vm.SkinFace = new CroppedBitmap(source, new Int32Rect(8, 8, 8, 8)); }
                catch { vm.SkinFace = null; }
            }
            else vm.SkinFace = null;
            vm.SkinCaption = "Скин профиля";
            vm.SkinSub = source.PixelWidth + "×" + source.PixelHeight + " px";
        }
    }
}
