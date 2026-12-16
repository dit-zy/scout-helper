using System;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Reflection;
using DitzyExtensions.Collection;

namespace ScoutHelper;

public static class Constants {
	#region plugin constants

	public const string PluginName = "Scout Helper";
	public static readonly string PluginVersion;
	public static readonly string PluginNamespace = PluginName.Replace(" ", "");

	public static readonly DateTime LatestPluginUpdate = DateTime.Parse("2024-07-01T00:00:00Z");

	public static readonly IList<string> PluginUpdates = new string[] {
		"updated to run on 7.0 Dawntrail.",
		"added support for 7.0 hunt marks.",
		"added an update notice popup (you're looking at it :P).",
		"added a notice mechanism on the main ui, to alert users to persistent important issues.",
	}.AsList();

	#endregion

	#region core constants

	public const string DefaultCopyTemplate = "{patch-emote} {patch} {#}/{#max} {world} [{tracker}](<{link}>)";
	public const string BearDataFile = @"Data\Bear.json";
	public const string SirenDataFile = @"Data\Siren.json";
	public const string TurtleDataFile = @"Data\Turtle.json";
	public const string PrimeDataFile = @"Data\Prime.json";

	public const string DiscordIconFilePrefix = @"Images\discord-logo";

	#endregion

	#region patch update constants

	public static readonly DateTime LatestNoticeUpdate = DateTime.Parse("2024-07-05T00:00:00Z");

	public static readonly IList<string> Notices = new string[] {
		// "Something important we don't want the user forgetting.",
		// "Something importanter we extra don't want the user forgetting for even longer.",
	}.AsList();

	#endregion

	#region web constants

	public static readonly MediaTypeWithQualityHeaderValue MediaTypeJson =
		MediaTypeWithQualityHeaderValue.Parse("application/json");

	public static readonly ProductInfoHeaderValue UserAgent = new ProductInfoHeaderValue(
		PluginNamespace,
		PluginVersion
	);

	public static readonly string DiscordUsername = "Scout Helper";

	public static readonly string DiscordAvatarUrl =
		"https://raw.githubusercontent.com/dit-zy/scout-helper/refs/heads/main/images/icon.png";

	internal static readonly string OtlpDefaultEndpoint = "https://otlp-gateway-prod-us-east-6.grafana.net/otlp/v1/logs";

	internal static readonly string OtlpDefaultKey =
		"MTk2NjU5NzpnbGNfZXlKdklqb2lNakF5TnpFeE15SXNJbTRp"
		+ "T2lKelkyOTFkRjlvWld4d1pYSWlMQ0pySWpvaU1GTlZOR3d4"
		+ "WlRJM1VXcFZkRlF5TnpsVVpsRTJTelpHSWl3aWJTSTZleUp5"
		+ "SWpvaWNISnZaQzExY3kxbFlYTjBMVE1pZlgwPQ==";

	#endregion

	static Constants() {
		PluginVersion = Assembly.GetCallingAssembly().GetName().Version?.ToString() ?? "?.?.?.?";
	}
}
