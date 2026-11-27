using System.Drawing;

namespace SDRSharp.HFDL
{
    // Icons embedded from Icons\*.png: name.png for the light theme, name_dark.png for the dark theme.
    public static class IconLoader
    {
        public static Bitmap Load(string name)
        {
            using (var stream = typeof(IconLoader).Assembly.GetManifestResourceStream("SDRSharp.HFDL.Icons." + name))
            {
                using (var image = Image.FromStream(stream))
                {
                    return new Bitmap(image);
                }
            }
        }
    }
}
