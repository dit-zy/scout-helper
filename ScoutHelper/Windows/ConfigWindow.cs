using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CSharpFunctionalExtensions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using ScoutHelper.Config;
using ScoutHelper.Localization;
using ScoutHelper.Managers;
using ScoutHelper.Utils;
using XIVHuntUtils.Managers;
using XIVHuntUtils.Models;
using static DitzyExtensions.MathUtils;
using static ScoutHelper.Utils.Utils;
using TrainMob = ScoutHelper.Models.TrainMob;

namespace ScoutHelper.Windows;

public class ConfigWindow : Window, IDisposable {
	private static readonly IList<TrainMob> PreviewTrainList = new[] {
			"Gourmand", "Chef's Kiss", "Little Mischief", "Poub"
		}
		.Select(name => new TrainMob(name, 3654, 1634, 3214, 2, V2(35, 64), false, DateTime.Now)
		)
		.ToImmutableList();

	private delegate void RefAction<T>(ref T value);

	private static readonly uint InputScalarStep = 1U;
	private static readonly Configuration DefaultConf = new();

	private readonly IPluginLog _log;
	private readonly IPlayerState _playerState;
	private readonly Configuration _conf;
	private readonly InitializationManager _initializationManager;
	private readonly ITerritoryManager _territoryManager;
#if DEBUG
	private readonly TurtleManager _turtleManager;
	private readonly HuntHelperManager _huntHelperManager;
#endif

	private string _fullTextTemplate;
	private string _previewFullText = string.Empty;
	private bool _wasFocused = true;
	private bool _fetchingInstances = false;
	private bool _lastInstanceFetchSuccessful = false;
	private DateTime _instanceSuccessDisplayCutoffTime = DateTime.UnixEpoch;

	public ConfigWindow(
		IPluginLog log,
		IPlayerState playerState,
		Configuration conf,
		InitializationManager initializationManager,
#if DEBUG
		TurtleManager turtleManager,
		HuntHelperManager huntHelperManager,
#endif
		ITerritoryManager territoryManager
	) : base(Strings.ConfigWindowTitle) {
		_log = log;
		_playerState = playerState;
		_conf = conf;
		_initializationManager = initializationManager;
		_territoryManager = territoryManager;
#if DEBUG
		_turtleManager = turtleManager;
		_huntHelperManager = huntHelperManager;
#endif

		_fullTextTemplate = _conf.CopyTemplate;

		SizeConstraints = new WindowSizeConstraints() {
			MinimumSize = V2(384, 256),
			MaximumSize = V2(float.MaxValue, float.MaxValue)
		};
	}

	public void Dispose() {
		UpdateConfig();

		GC.SuppressFinalize(this);
	}

	public override void OnOpen() {
		_previewFullText = ComputePreviewFullText();

		if (!_initializationManager.InitializedInstances) {
			_initializationManager.FetchTerritoryInstances();
		}
	}

	public override void OnClose() {
		UpdateConfig();
	}

	private void UpdateConfig() {
		_conf.CopyTemplate = _fullTextTemplate;
		_conf.Save();

		_log.Debug("config saved");
	}

	public override void Draw() {
		if (!IsFocused && _wasFocused) UpdateConfig();

		_wasFocused = IsFocused;

		if (ImGui.BeginTabBar("conf_tabs")) {
			DrawTab("INFO", DrawInfoTab);
			DrawTab("TEMPLATE", DrawTemplateTab);
			DrawTab("ADVANCED", DrawAdvancedTab);
			DrawTab("TWEAKS", DrawTweaksTab);
			ImGui.EndTabBar();
		}
	}

	private static void DrawTab(string label, Action contentAction) {
		if (ImGui.BeginTabItem(label)) {
			if (ImGui.BeginChild("tab_content")) {
				contentAction();
				ImGui.EndChild();
			}
			ImGui.EndTabItem();
		}
	}

	private void DrawInfoTab() {
		if (Constants.Notices.IsNotEmpty()) {
			DrawNoticesSection();
			ImGuiPlus.Separator();
		}

		DrawDataCollectionSection();
	}

	private static void DrawNoticesSection() {
		ImGuiPlus.Heading("NOTICES");
		ImGuiPlus.ParagraphSpacing();
		ImGui.TextWrapped(
			"the current active notices. here you can see the current notices even if you've dismissed them."
		);

		ImGuiPlus.ParagraphSpacing();
		var tableId = "notices";
		ImGuiPlus.BulletedList(tableId, Constants.Notices);
	}

	private void DrawDataCollectionSection() {
		ImGuiPlus.Heading(Strings.ConfigWindowAnalyticsHeading);

		ImGuiPlus.ParagraphSpacing();
		ImGuiPlus.MultiParagraphText(Strings.ConfigWindowAnalyticsDescription.Split("\n"));

		ImGuiPlus.ParagraphSpacing();
		using (var tree = ImRaii.TreeNode(Strings.ConfigWindowAnalyticsDataTreeLabel)) {
			if (tree) {
				ImGui.TextWrapped(Strings.ConfigWindowAnalyticsDataListDescription);
				ImGuiPlus.BulletedList("data list", Strings.ConfigWindowAnalyticsDataList.Split("\n"));
			}
		}

		ImGuiPlus.ParagraphSpacing();
		ImGui.Checkbox(Strings.ConfigWindowAnalyticsCheckbox, ref _conf.OtlpCollectMetrics);
	}

	private void DrawTemplateTab() {
		ImGuiPlus.Heading(Strings.ConfigWindowSectionLabelFullText);
		ImGuiPlus.ParagraphSpacing();
		DrawTextInput();
		DrawTemplatePreview();
		ImGui.NewLine();
		DrawTemplateDescription();
	}

	private void DrawAdvancedTab() {
		ImGuiPlus.Heading("INSTANCES");
		ImGuiPlus.ParagraphSpacing();
		DrawConfigTextInput(nameof(Configuration.InstancesWebFetchUrl), ref _conf.InstancesWebFetchUrl);
		{
			var fetchButtonSize = ImGuiHelpers.GetButtonSize("re-fetch instances");
			if (DateTime.UtcNow < _instanceSuccessDisplayCutoffTime) {
				using (ImRaii.Disabled()) {
					var icon = _lastInstanceFetchSuccessful ? FontAwesomeIcon.Check : FontAwesomeIcon.Times;
					var fgCol = _lastInstanceFetchSuccessful ? ImGuiColors.SuccessForeground : ImGuiColors.ErrorForeground;
					var bgCol = _lastInstanceFetchSuccessful ? ImGuiColors.SuccessBackground : ImGuiColors.ErrorBackground;
					ImGuiPlus.WithStyle((ImGuiCol.Text, fgCol), (ImGuiCol.Button, bgCol)).Do(() => {
							ImGuiComponents.IconButton(icon, fetchButtonSize / ImGuiHelpers.GlobalScale);
						}
					);
				}
			} else {
				var fetchInstancesClicked = _fetchingInstances
					? ImGuiComponents.IconButton(FontAwesomeIcon.Spinner, fetchButtonSize / ImGuiHelpers.GlobalScale)
					: ImGui.Button("re-fetch instances", fetchButtonSize);
				if (fetchInstancesClicked) {
					_fetchingInstances = true;
					_initializationManager
						.FetchTerritoryInstances()
						.ContinueWith(task => {
								_fetchingInstances = false;
								_instanceSuccessDisplayCutoffTime = DateTime.UtcNow + TimeSpan.FromSeconds(3);
								_lastInstanceFetchSuccessful = task.IsCompletedSuccessfully && task.Result.IsSuccess;
							}
						);
				}
			}
		}

		ImGuiPlus.Separator();

		ImGuiPlus.Heading("DISCORD");
		ImGuiPlus.ParagraphSpacing();
		DrawConfigTextInput(nameof(Configuration.DiscordWebhook), ref _conf.DiscordWebhook);
		DrawConfigCheckboxInput(nameof(Configuration.DiscordShowButton), ref _conf.DiscordShowButton);
		DrawConfigCheckboxInput(nameof(Configuration.DiscordSkipConfirmation), ref _conf.DiscordSkipConfirmation);
		DrawConfigCheckboxInput(nameof(Configuration.DiscordEnableGenAltClick), ref _conf.DiscordEnableGenAltClick);

#if DEBUG
		ImGuiPlus.Separator();
		if (ImGui.Button("Gen Test Turtle Scouts")) {
			SubmitTurtleTestScouts();
		}
		ImGui.Checkbox("Use Hunt Helper Debug Train?", ref _huntHelperManager.DebugTrain);
#endif
	}

#if DEBUG
	private void SubmitTurtleTestScouts() {
		var mobIds = _turtleManager
			.MobIdToTurtleId
			.SelectEntries((mobId, turtData) => ((int)turtData.turtleMobId, mobId))
			.AsDict();
		var territoryIds = _turtleManager
			.TerritoryIdToTurtleData
			.SelectEntries((territoryId, turtData) => ((int)turtData.TurtleId, territoryId))
			.AsDict();

		_turtleManager.UpdateCurrentSession(
			new[] {
					(234, 1187, V2(28, 23)),
					(235, 1187, V2(8, 25)),
					(244, 1188, V2(9, 8)),
					(245, 1188, V2(20, 28)),
					(254, 1189, V2(21, 28)),
					(255, 1189, V2(32, 16)),
				}.SelectEntries((mobId, territoryId, pos) =>
					new TrainMob("", mobIds[mobId], territoryIds[territoryId], 0, null, pos, false, DateTime.Now)
				)
				.AsList()
		).ContinueWith(t => {
				if (t is { IsCompletedSuccessfully: true, Result: TurtleHttpStatus.Success }) {
					_log.Debug("test scouts submitted");
				} else {
					_log.Debug("failed to submit test scouts");
				}
			}
		);
	}
#endif

	private void DrawTweaksTab() {
		DrawTweaksTrackerConfigs();
		ImGuiPlus.Separator();
		DrawTweaksInstances();
	}

	private void DrawTweaksTrackerConfigs() {
		ImGuiPlus.Heading("TRACKERS");
		ImGuiPlus.ParagraphSpacing();

		ImGui.TextWrapped("reconfigure various internal values associated with the different trackers.");
		ImGuiPlus.ParagraphSpacing();
		ImGui.TextWrapped(
			"NOTE: when scout helper updates one of these values in a new version, those new values will override any customizations you have here."
		);
		ImGuiPlus.ParagraphSpacing();

		if (ImGui.Button("RESET ALL")) {
			_conf.BearApiBaseUrl = DefaultConf.BearApiBaseUrl;
			_conf.BearApiTrainPath = DefaultConf.BearApiTrainPath;
			_conf.BearSiteTrainUrl = DefaultConf.BearSiteTrainUrl;
			_conf.BearTrainName = DefaultConf.BearTrainName;
			_conf.SirenBaseUrl = DefaultConf.SirenBaseUrl;
			_conf.TurtleApiBaseUrl = DefaultConf.TurtleApiBaseUrl;
			_conf.TurtleApiTrainPath = DefaultConf.TurtleApiTrainPath;
			_conf.TurtleApiSpawnOccupiedPath = DefaultConf.TurtleApiSpawnOccupiedPath;
			_conf.TurtleBaseUrl = DefaultConf.TurtleBaseUrl;
			_conf.TurtleTrainPath = DefaultConf.TurtleTrainPath;
			_conf.PrimeBaseUrl = DefaultConf.PrimeBaseUrl;
		}
		if (ImGui.IsItemHovered()) ImGuiPlus.CreateTooltip("reset all tracker configs to their defaults.");

		if (ImGui.TreeNode("BEAR")) {
			DrawConfigTextInput(nameof(Configuration.BearApiBaseUrl), ref _conf.BearApiBaseUrl);
			DrawConfigTextInput(nameof(Configuration.BearApiTrainPath), ref _conf.BearApiTrainPath);
			DrawConfigTextInput(nameof(Configuration.BearSiteTrainUrl), ref _conf.BearSiteTrainUrl);
			DrawConfigTextInput(nameof(Configuration.BearTrainName), ref _conf.BearTrainName);
			ImGui.TreePop();
		}

		if (ImGui.TreeNode("SIREN")) {
			DrawConfigTextInput(nameof(Configuration.SirenBaseUrl), ref _conf.SirenBaseUrl);
			ImGui.TreePop();
		}

		if (ImGui.TreeNode("TURTLE")) {
			DrawConfigTextInput(nameof(Configuration.TurtleApiBaseUrl), ref _conf.TurtleApiBaseUrl);
			DrawConfigTextInput(nameof(Configuration.TurtleApiTrainPath), ref _conf.TurtleApiTrainPath);
			DrawConfigTextInput(nameof(Configuration.TurtleApiSpawnOccupiedPath), ref _conf.TurtleApiSpawnOccupiedPath);
			DrawConfigTextInput(nameof(Configuration.TurtleBaseUrl), ref _conf.TurtleBaseUrl);
			DrawConfigTextInput(nameof(Configuration.TurtleTrainPath), ref _conf.TurtleTrainPath);
			ImGui.TreePop();
		}

		if (ImGui.TreeNode("PRIME")) {
			DrawConfigTextInput(nameof(Configuration.PrimeBaseUrl), ref _conf.PrimeBaseUrl);
			ImGui.TreePop();
		}
	}

	private static void DrawConfigCheckboxInput(string configName, ref bool configRef) {
		DrawConfigInput(configName, ref configRef, (ref v) => ImGui.Checkbox(configName, ref v));
	}

	private static void DrawConfigTextInput(string configName, ref string configRef) {
		DrawConfigInput(configName, ref configRef, (ref v) => ImGui.InputText(configName, ref v, 256));
	}

	private static void DrawConfigInput<T>(string configName, ref T configRef, RefAction<T> inputDrawAction) {
		var defaultValue = (T)typeof(Configuration).GetField(configName)!.GetValue(DefaultConf)!;
		ImGui.BeginDisabled(defaultValue.Equals(configRef));
		if (ImGuiComponents.IconButton(FontAwesomeIcon.Undo)) {
			configRef = defaultValue;
		}
		ImGui.EndDisabled();
		if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
			ImGuiPlus.CreateTooltip($"reset to default:\n{defaultValue}", 20);
		ImGui.SameLine();
		inputDrawAction(ref configRef);
	}

	private void DrawTweaksInstances() {
		ImGuiPlus.Heading(Strings.ConfigWindowTweaksSectionLabelInstances);
		ImGuiPlus.ParagraphSpacing();

		ImGui.TextWrapped(Strings.ConfigWindowTweaksInstanceDescription);
		ImGuiPlus.ParagraphSpacing();
		ImGui.TextWrapped(Strings.ConfigWindowTweaksInstanceDescriptionNote);
		ImGuiPlus.ParagraphSpacing();

		if (ImGui.Button(Strings.ConfigWindowTweaksInstanceResetButton)) {
			GetEnumValues<Territory>()
				.SelectResults(territory => _territoryManager
					.GetTerritoryId(territory.Name())
					.Map(territoryId => (
							territoryId,
							_conf.LatestPatchInstances
								.Where(instances => instances.Item1.Id() == territoryId)
								.Select(instances => instances.Item2)
								.FirstOrDefault(1U)
						)
					)
				)
				.ForEachError(error => _log.Debug(error))
				.Value
				.UseToUpdate(_conf.Instances);
		}
		if (ImGui.IsItemHovered()) {
			ImGuiPlus.CreateTooltip(Strings.ConfigWindowTweaksInstanceResetTooltip);
		}

		var textSize = ImGui.CalcTextSize("8 ");
		var buttonsSize = ImGuiHelpers.GetButtonSize(" +  ");
		var spacing = ImGui.GetStyle().ItemSpacing;
		var inputSize = (textSize + 2 * (buttonsSize + spacing)).X;
		(Enum.GetValuesAsUnderlyingType<Patch>() as Patch[])!
			.OrderDescending()
			.ForEach(patch => {
					if (ImGui.TreeNode(patch.ToString())) {
						ImGui.PushItemWidth(inputSize);
						DrawPatchInstanceInputs(patch);
						ImGui.PopItemWidth();
						ImGui.TreePop();
					}
				}
			);
	}

	private unsafe void DrawPatchInstanceInputs(Patch patch) {
		var stepSize = InputScalarStep;
		var stepSizePointer = (IntPtr)Unsafe.AsPointer(ref stepSize);
		patch
			.HuntMaps()
			.ForEach(map => _territoryManager
				.FindTerritoryId(map.Name())
				.Select(mapId => ImGui.InputScalar<uint>(
						" " + _territoryManager.GetTerritoryName(mapId).Value,
						ImGuiDataType.U8,
						_conf.Instances.GetValuePointer(mapId),
						in stepSize,
						0U,
						"%d"
					)
				)
			);
	}

	private void DrawTextInput() {
		var textWasEdited = ImGui.InputTextMultiline(
			"##template input",
			ref _fullTextTemplate,
			255,
			ImGui.GetContentRegionAvail() with { Y = ImGui.GetFontSize() * 4.75f }
		);
		if (ImGui.IsItemDeactivatedAfterEdit()) UpdateConfig();
		if (textWasEdited) _previewFullText = ComputePreviewFullText();

		if (ImGui.Button(Strings.ConfigWindowTemplateResetButton)) {
			_fullTextTemplate = Constants.DefaultCopyTemplate;
			UpdateConfig();
		}
		if (ImGui.IsItemHovered()) {
			ImGuiPlus.CreateTooltip($"{Strings.ConfigWindowTemplateResetTooltip}:\n    {Constants.DefaultCopyTemplate}");
		}
	}

	private void DrawTemplatePreview() {
		ImGui.Text(Strings.ConfigWindowPreviewLabel);
		ImGui.Indent();
		ImGui.TextDisabled(_previewFullText);
		ImGui.Unindent();
	}

	private static void DrawTemplateDescription() {
		ImGui.Text(Strings.ConfigWindowDescriptionLabel);
		ImGuiPlus.ParagraphSpacing();
		ImGui.TextWrapped(Strings.ConfigWindowTemplateDesc);
		ImGuiPlus.ParagraphSpacing();
		ImGui.Indent();
		ImGui.TextWrapped(Strings.ConfigWindowTemplateVariables);
		ImGui.Unindent();
	}

	private string ComputePreviewFullText() => FormatTemplate(
		_fullTextTemplate,
		PreviewTrainList,
		"bear",
		_playerState.WorldName(),
		Patch.SHB,
		"https://example.com"
	);
}

internal static class ConfigWindowExtensions {
	public static Span<uint> GetValuePointer<K>(this Dictionary<K, uint> source, K key) where K : notnull {
		return new Span<uint>(ref CollectionsMarshal.GetValueRefOrNullRef(source, key));
	}
}
