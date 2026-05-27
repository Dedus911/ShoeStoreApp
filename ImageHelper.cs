using System.IO;
using System.Windows.Media.Imaging;

namespace ShoeStoreApp;

/// <summary>
/// Загрузка изображений для WPF (логотип и т.п.).
/// </summary>
public static class ImageHelper
{
    public static BitmapImage? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.EndInit();
        image.Freeze();
        return image;
    }
}
