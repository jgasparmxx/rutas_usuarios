using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace AdministracionSenderistas.Services;

public static class ImageLoaderService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    private static readonly ConcurrentDictionary<string, Bitmap?> MemoryCache = new();
    private static readonly ConcurrentDictionary<string, byte[]?> BytesCache = new();

    public static void CacheImage(string url, Bitmap? bitmap, byte[]? bytes)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        MemoryCache[url] = bitmap;
        BytesCache[url] = bytes;
    }

    public static async Task<byte[]?> LoadImageBytesAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url == "null")
            return null;

        if (BytesCache.TryGetValue(url, out var cachedBytes) && cachedBytes != null && cachedBytes.Length > 0)
            return cachedBytes;

        try
        {
            byte[]? data = null;
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                data = await HttpClient.GetByteArrayAsync(url);
            }
            else if (url.StartsWith("data:image", StringComparison.OrdinalIgnoreCase))
            {
                int commaIndex = url.IndexOf(',');
                if (commaIndex >= 0)
                {
                    string base64Data = url[(commaIndex + 1)..];
                    data = Convert.FromBase64String(base64Data);
                }
            }
            else if (File.Exists(url))
            {
                data = await File.ReadAllBytesAsync(url);
            }

            if (data != null && data.Length > 0)
            {
                BytesCache[url] = data;
                return data;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ImageLoaderService] Error loading bytes from '{url}': {ex.Message}");
        }

        return null;
    }

    public static async Task<Bitmap?> LoadImageAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url == "null")
            return null;

        if (MemoryCache.TryGetValue(url, out var cached))
            return cached;

        try
        {
            byte[]? data = await LoadImageBytesAsync(url);
            if (data != null && data.Length > 0)
            {
                using var ms = new MemoryStream(data);
                var bmp = new Bitmap(ms);
                MemoryCache[url] = bmp;
                return bmp;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ImageLoaderService] Error decoding image from '{url}': {ex.Message}");
        }

        MemoryCache[url] = null;
        return null;
    }
}
