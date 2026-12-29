// Stand-ins for the parts of .NET Framework that Terraria mentions and .NET 10
// no longer comes with. They only need to exist: on Linux the game doesn't use
// what they did.

using System;

namespace System.IO
{
    // For worlds made by a later version of the game.
    public class FileFormatException : FormatException
    {
        public FileFormatException(string message) : base(message) { }
    }
}

namespace System.Security
{
    public abstract class CodeAccessPermission
    {
        public void Demand() { } // always allowed
    }
}

namespace System.Security.Permissions
{
    public enum ReflectionPermissionFlag { }

    public sealed class ReflectionPermission : CodeAccessPermission
    {
        public ReflectionPermission(ReflectionPermissionFlag flag) { }
    }

    public sealed class SecurityPermission : CodeAccessPermission
    {
        public SecurityPermission(PermissionState state) { }
        public SecurityPermission(SecurityPermissionFlag flag) { }
    }
}

// Camera mode uses FNA to save pictures on Linux, and these on Windows.
namespace System.Drawing
{
    using System.Drawing.Imaging;

    public abstract class Image : IDisposable
    {
        public void Dispose() { }
        public void Save(string filename, ImageFormat format) { }
    }

    public sealed class Bitmap : Image
    {
        public Bitmap(int width, int height) { }
        public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format) { return null; }
        public void UnlockBits(BitmapData bitmapdata) { }
    }
}

namespace System.Drawing.Imaging
{
    public enum ImageLockMode { }
    public enum PixelFormat { }

    public sealed class ImageFormat
    {
        public static ImageFormat Png { get { return null; } }
    }

    public sealed class BitmapData
    {
        public IntPtr Scan0 { get { return IntPtr.Zero; } }
    }
}
