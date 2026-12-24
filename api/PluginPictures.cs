using System.Threading.Tasks;

namespace RustLegacy;

/// <summary>Web pictures a plugin shows in the world (<see cref="PluginEffect"/>, <see cref="PluginPoster"/>), loaded by each player's machine, which
/// checks their site itself (<see cref="RichChat.SafeImagePath"/>): a server must not learn the address of its players.</summary>
public static class PluginPictures
{
	const int MaxSide = 2048;
	/// <summary>About 200 MB with their mips.</summary>
	const long MaxPixels = 40_000_000;

	static readonly Dictionary<string, Task<Texture>> _loaded = new();
	static long _pixels;

	/// <summary>Null when the address is refused, the picture missing or too big.</summary>
	internal static Task<Texture> Load( string url )
	{
		if ( Application.IsDedicatedServer || RichChat.SafeImagePath( url ) is null ) return Task.FromResult<Texture>( null );
		if ( _loaded.TryGetValue( url, out var known ) ) return known;
		// those on screen keep their own texture, the others are freed
		if ( _pixels > MaxPixels || _loaded.Count > 200 ) { _loaded.Clear(); _pixels = 0; }
		return _loaded[url] = Fetch( url );
	}

	static async Task<Texture> Fetch( string url )
	{
		Texture picture = null;
		try { picture = await Texture.LoadAsync( url, false ); }
		catch ( Exception e ) { Log.Warning( $"[Plugins] picture {url}: {e.Message}" ); }
		if ( picture is null || !picture.IsValid() || picture.Width > MaxSide || picture.Height > MaxSide )
		{
			Log.Warning( $"[Plugins] picture not shown (missing, or over {MaxSide} px): {url}" );
			return null;
		}
		_pixels += (long)picture.Width * picture.Height;
		return picture;
	}
}
