using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using Dalamud.Game.Text;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DitzyExtensions.Functional;
using ScoutHelper.Models;

namespace ScoutHelper.Utils;

public static partial class XivExtensions {
	[GeneratedRegex(@" \d{1,2}$")] private static partial Regex InstanceRegex();

	public static string WorldName(this IPlayerState playerState) =>
		playerState.CurrentWorld.ValueNullable?.Name.ToString() ?? "Unknown World";

	public static string PlayerTag(this IPlayerState playerState) =>
		playerState
			.Let(player => {
					var playerName = player.CharacterName;
					var worldName = player.HomeWorld.ValueNullable?.Name.ToString() ?? "Unknown World";
					return $"{playerName}@{worldName}";
				}
			);

	public static string PluginFilePath(this IDalamudPluginInterface pluginInterface, string dataFilename) =>
		Path.Combine(
			pluginInterface.AssemblyLocation.Directory?.FullName!,
			dataFilename
		);

	public static void TaggedPrint(this IChatGui chatGui, string message) {
		chatGui.Print(
			new XivChatEntry {
				Type = XivChatType.Echo,
				Message = $"[{Plugin.Name}] {message}",
			}
		);

#if DEBUG
		Plugin.Log.Debug($"chat message: {message}");
#endif
	}

	public static void TaggedPrintError(this IChatGui chatGui, string message) {
		chatGui.PrintError(message, Plugin.Name);

#if DEBUG
		Plugin.Log.Debug($"chat error message: {message}");
#endif
	}

	public static Maybe<TrainMob> FindMob(this IEnumerable<TrainMob> mobList, uint mobId, uint? instance = null) =>
		Maybe.From(mobList.FirstOrDefault(mob => mob.MobId == mobId && mob.Instance == instance));

	public static string UnInstanced(this string mobName) => InstanceRegex().Replace(mobName, "");

	public static uint? Instance(this string mobName) => InstanceRegex()
		.Match(mobName)
		.AsMaybe()
		.Where(match => match.Success)
		.Map(match => uint.Parse(match.Value))
		.GetValueOrDefault();

	public static string AsEchoString(this float value) =>
		value.ToString("F1", CultureInfo.InvariantCulture);

	public static string AsEchoString(this Vector2 vector) =>
		$"({vector.X.AsEchoString()}, {vector.Y.AsEchoString()})";
}
