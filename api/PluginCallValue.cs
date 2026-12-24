using System.Globalization;

namespace RustLegacy;

/// <summary>Values of a call between plugins (<see cref="RustPlugin.CallPlugin{T}"/>) crossing to a plugin that answers in text, and back.
/// Runs on the host, where plugins run.</summary>
public static class PluginCallValue
{
	/// <summary>A value as text: numbers with a dot whatever the server's language.</summary>
	public static string Text( object value ) => value switch
	{
		null => null,
		string s => s,
		IFormattable f => f.ToString( null, CultureInfo.InvariantCulture ),
		_ => value.ToString(),
	};

	/// <summary>The answer as the caller's type: as is, or read from its text ("50" for an int); default when it does not fit.</summary>
	public static T As<T>( object value, Func<object, string> text )
	{
		if ( value is T same ) return same;
		if ( typeof( T ) == typeof( string ) ) return (T)(object)text( value );
		if ( value is null ) return default;
		var s = text( value );
		var type = Nullable.GetUnderlyingType( typeof( T ) ) ?? typeof( T );
		var inv = CultureInfo.InvariantCulture;
		object read =
			type == typeof( int ) && int.TryParse( s, NumberStyles.Integer, inv, out var i ) ? (object)i
			: type == typeof( long ) && long.TryParse( s, NumberStyles.Integer, inv, out var l ) ? (object)l
			: type == typeof( float ) && float.TryParse( s, NumberStyles.Float, inv, out var f ) ? (object)f
			: type == typeof( double ) && double.TryParse( s, NumberStyles.Float, inv, out var d ) ? (object)d
			: type == typeof( bool ) && bool.TryParse( s, out var b ) ? (object)b
			: null;
		return read is null ? default : (T)read;
	}
}
