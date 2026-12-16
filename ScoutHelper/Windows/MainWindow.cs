using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Dalamud.Utility.Numerics;
using DitzyExtensions;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using ScoutHelper.Config;
using ScoutHelper.Localization;
using ScoutHelper.Managers;
using ScoutHelper.Utils;
using XIVHuntUtils.Models;
using static DitzyExtensions.MathUtils;
using static ScoutHelper.Utils.Utils;
using TrainMob = ScoutHelper.Models.TrainMob;

namespace ScoutHelper.Windows;

public class MainWindow : Window, IDisposable {
	private static readonly bool NoticeHasBorder = true;

	private static readonly Vector4 DangerFgColor = Color(255, 235, 242);
	private static readonly Vector4 DangerBgColor = Color(181, 0, 69);

	private static readonly IList<(ImGuiCol, Vector4)> NoticeStyleColors = new[] {
		(ImGuiCol.FrameBg, DangerBgColor),
		(ImGuiCol.Button, DangerBgColor),
		(ImGuiCol.ButtonHovered, DangerFgColor),
		(ImGuiCol.Border, DangerFgColor),
		(ImGuiCol.Text, DangerFgColor),
	}.AsList();

	private readonly IFramework _framework;
	private readonly IPluginLog _log;
	private readonly IPlayerState _playerState;
	private readonly Configuration _conf;
	private readonly IChatGui _chat;
	private readonly InitializationManager _initializationManager;
	private readonly HuntHelperManager _huntHelperManager;
	private readonly BearManager _bearManager;
	private readonly SirenManager _sirenManager;
	private readonly TurtleManager _turtleManager;
	private readonly PrimeManager _primeManager;
	private readonly DiscordManager _discordManager;
	private readonly MetricsManager _metricsManager;
	private readonly ConfigWindow _configWindow;

	private readonly Lazy<Vector2> _buttonSize;
	private readonly IList<string> _notices;
	private readonly Lazy<float> _noticeFrameHeight;
	private readonly Lazy<float> _noticeFrameWrap;
	private readonly Lazy<float> _noticeFrameBorderSize;
	private readonly Lazy<Vector2> _noticeAckButtonPos;
	private readonly ISet<int> _alreadyContributedMobs = new HashSet<int>();

	private bool _isCopyModeFullText;
	private uint _copyModeSelection;
	private bool _allNoticesAcknowledged;
	private Vector4 _noticeAckButtonColor = DangerFgColor;
	private string _latestGeneratedText = "";

	// turtle stuff
	private string _collabInput = "";
	private string _collabLink = "";
	private bool _closeTurtleCollabPopup = false;

	// discord stuff
	private bool _postToDiscord = false;

	private bool DiscordEnabled => !string.IsNullOrWhiteSpace(_conf.DiscordWebhook);

	private Vector2 ButtonSize => _buttonSize.Value;

	public MainWindow(
		IFramework framework,
		IPluginLog log,
		IPlayerState playerState,
		Configuration conf,
		IChatGui chat,
		InitializationManager initializationManager,
		HuntHelperManager huntHelperManager,
		BearManager bearManager,
		SirenManager sirenManager,
		TurtleManager turtleManager,
		PrimeManager primeManager,
		DiscordManager discordManager,
		MetricsManager metricsManager,
		ConfigWindow configWindow
	) : base(
		Strings.MainWindowTitle,
		ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar
	) {
		_framework = framework;
		_log = log;
		_playerState = playerState;
		_conf = conf;
		_chat = chat;
		_initializationManager = initializationManager;
		_huntHelperManager = huntHelperManager;
		_bearManager = bearManager;
		_sirenManager = sirenManager;
		_turtleManager = turtleManager;
		_primeManager = primeManager;
		_discordManager = discordManager;
		_metricsManager = metricsManager;
		_configWindow = configWindow;

		_isCopyModeFullText = _conf.IsCopyModeFullText;
		_copyModeSelection = _isCopyModeFullText ? 1U : 0U;

		SizeConstraints = new WindowSizeConstraints {
			MinimumSize = new Vector2(64, 32),
			MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
		};
		TitleBarButtons.Add(
			new TitleBarButton() {
				Click = _ => _configWindow.IsOpen = true,
				Icon = FontAwesomeIcon.Cog,
				IconOffset = V2(2, 1),
				ShowTooltip = () => ImGuiPlus.CreateTooltip("open the scout helper settings window"),
			}
		);

		// lazy calculate a full width button size required to
		_buttonSize = new Lazy<Vector2>(() => {
				try {
					var spacing = ImGui.GetStyle().ItemSpacing.Y;
					var padding = ImGui.GetStyle().FramePadding;
					var buttonSize = new[] {
							[Strings.BearButton],
							[Strings.SirenButton],
							[Strings.TurtleButton, Strings.TurtleCollabButton],
							new[] { Strings.CopyModeLinkButton, Strings.CopyModeFullTextButton, },
						}
						.Select(labels => labels
							.Select(s => ImGuiHelpers.GetButtonSize(s))
							.Aggregate((a, b) => new Vector2(a.X + b.X + spacing, Math.Max(a.Y, b.Y)))
						)
						.MaxBy(size => size.X);
					// buttonSize.X += 4 * ImGui.GetFontSize(); // add some horizontal padding
					buttonSize.X += ImGui.CalcTextSize("____").X; // add some horizontal padding
					return buttonSize;
				} catch (Exception e) {
					_log.Error(e, "error while determining button size.");
					throw;
				}
			}
		);

		_notices = Constants
			.Notices
			.Where(notice => !_conf.AcknowledgedNotices.Contains(notice))
			.AsList();
		_allNoticesAcknowledged = _notices.IsEmpty();

		_noticeFrameBorderSize = new Lazy<float>(() => ImGuiHelpers.GlobalScale * (NoticeHasBorder ? 1 : 0));
		_noticeFrameWrap = new Lazy<float>(() => new[] {
				ButtonSize.X,
				-2 * ImGui.GetStyle().FramePadding.X,
				-ImGui.CalcTextSize(ImGuiPlus.BulletChar).X,
			}.Sum()
		);
		var noticeAckButtonSize = new Lazy<Vector2>(() => ImGuiHelpers.GetButtonSize(Strings.MainWindowNoticesAck));
		_noticeFrameHeight = new Lazy<float>(() => new[] {
				2 * ImGui.GetStyle().FramePadding.Y,
				ImGui.CalcTextSize(Strings.MainWindowSectionLabelNotices).Y,
				4 * ImGui.GetStyle().ItemSpacing.Y,
				noticeAckButtonSize.Value.Y,
				2 * _noticeFrameBorderSize.Value,
				_notices
					.Select(notice =>
						ImGui.CalcTextSize(notice, wrapWidth: _noticeFrameWrap.Value).Y
						+ ImGui.GetStyle().ItemSpacing.Y
					)
					.Sum(),
			}.Sum()
		);
		_noticeAckButtonPos = new Lazy<Vector2>(() => V2(
				(ButtonSize.X - noticeAckButtonSize.Value.X) / 2,
				_noticeFrameHeight.Value - noticeAckButtonSize.Value.Y - ImGui.GetStyle().FramePadding.Y -
				2 * _noticeFrameBorderSize.Value
			)
		);
	}

	public void Dispose() {
		_conf.IsCopyModeFullText = _isCopyModeFullText;
		_conf.Save();

		GC.SuppressFinalize(this);
	}

	public override void OnOpen() {
		if (!_initializationManager.InitializedInstances) {
			_initializationManager.FetchTerritoryInstances();
		}
	}

	public override void Draw() {
		DrawNotices();

		DrawModeButtons();

		ImGuiPlus.Separator();

		DrawGeneratorButtons();

		if (DiscordEnabled && _conf.DiscordShowButton) {
			ImGuiPlus.Separator();
			DrawDiscordSection();
		}

		DrawDiscordVerifyPopup();

		DrawMetricsConsentPopup();
	}

	private unsafe void DrawNotices() {
		if (_allNoticesAcknowledged) return;

		var textColor = *ImGui.GetStyleColorVec4(ImGuiCol.Text);

		ImGuiPlus
			.WithStyle(NoticeStyleColors)
			.Do(() => {
					var startedChildFrame = ImGui.BeginChildFrame(
						ImGui.GetID("notice panel"),
						ButtonSize.WithY(_noticeFrameHeight.Value),
						ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.AlwaysAutoResize
					);
					if (!startedChildFrame) return;

					ImGuiHelpers.CenteredText(Strings.MainWindowSectionLabelNotices);
					ImGuiPlus
						.WithStyle(ImGuiStyleVar.CellPadding, V2(0, 0))
						.Do(() => {
								if (!ImGui.BeginTable("notices", 2, ImGuiTableFlags.SizingFixedFit))
									return;

								_notices.ForEach(notice => {
										ImGui.TableNextRow();
										ImGui.TableNextColumn();
										ImGui.Text(ImGuiPlus.BulletChar);

										ImGui.TableNextColumn();
										ImGui.PushTextWrapPos(_noticeFrameWrap.Value + ImGui.GetCursorPosX());
										ImGui.TextWrapped(notice);
										ImGui.PopTextWrapPos();
									}
								);

								ImGui.EndTable();
							}
						);

					ImGui.Dummy(2 * V2(0, ImGui.GetStyle().ItemSpacing.Y));
					ImGuiPlus
						.WithStyle(ImGuiCol.Text, _noticeAckButtonColor)
						.WithStyle(ImGuiStyleVar.FrameBorderSize, _noticeFrameBorderSize.Value)
						.Do(() => {
								ImGui.SetCursorPos(_noticeAckButtonPos.Value);
								if (!ImGui.Button(Strings.MainWindowNoticesAck)) return;

								_conf.AcknowledgedNotices.AddRange(_notices);
								_conf.Save();
								_allNoticesAcknowledged = true;
							}
						);
					ImGuiPlus.WithStyle(ImGuiCol.Text, textColor).Do(() => {
							if (ImGui.IsItemHovered()) {
								ImGuiPlus.CreateTooltip(Strings.MainWindowNoticesAckTooltip);
								_noticeAckButtonColor = DangerBgColor;
							} else {
								_noticeAckButtonColor = DangerFgColor;
							}
						}
					);

					ImGui.EndChildFrame();

					ImGuiPlus.Separator();
				}
			);
	}

	private void DrawModeButtons() {
		ImGuiHelpers.CenteredText(Strings.MainWindowSectionLabelMode);

		ImGui.SameLine();
		if (ImGuiPlus.ClickableHelpMarker(DrawModeTooltipContents)) {
			_configWindow.IsOpen = true;
		}

		var copyModes = new[] { Strings.CopyModeLinkButton, Strings.CopyModeFullTextButton };
		if (ImGuiPlus.ToggleBar("mode", ref _copyModeSelection, ButtonSize, copyModes))
			_isCopyModeFullText = _copyModeSelection == 1;
	}

	private static void DrawModeTooltipContents() {
		ImGui.TextUnformatted(Strings.CopyModeTooltipSummary);

		ImGui.NewLine();

		ImGui.TextUnformatted(Strings.CopyModeLinkButton);
		ImGui.Indent();
		ImGui.TextUnformatted(Strings.CopyModeTooltipLinkDesc);
		ImGui.Unindent();

		ImGui.NewLine();

		ImGui.TextUnformatted(Strings.CopyModeFullTextButton);
		ImGui.Indent();
		ImGui.TextUnformatted(Strings.CopyModeTooltipFullTextDesc);
		ImGui.Unindent();
	}

	private void DrawGeneratorButtons() {
		ImGuiHelpers.CenteredText(Strings.MainWindowSectionLabelGenerators);

		DrawBearButton();

		DrawSirenButton();

		DrawTurtleButtons();
		if (ImGui.BeginPopup("turtle collab popup")) {
			if (_closeTurtleCollabPopup) {
				_closeTurtleCollabPopup = false;
				ImGui.CloseCurrentPopup();
			} else {
				DrawTurtleCollabPopup();
			}
			ImGui.EndPopup();
		}

		DrawPrimeButton();
	}

	private void DrawSirenButton() {
		var buttonState = GeneratorButton(
			"siren_button",
			Strings.SirenButton,
			ButtonSize,
			ImDrawFlags.RoundCornersAll,
			Strings.SirenButtonTooltip
		);

		if (!buttonState.gen) return;

		_chat.TaggedPrint("Generating Siren link...");
		IncrementTrackerMetric("siren", buttonState.disc);
		GenerateLink(
			train => _sirenManager.GenerateSirenLink(train),
			(trainList, sirenLink) => {
				sirenLink
					.ForEachError(errorMessage => _chat.TaggedPrintError(errorMessage))
					.Value
					.Execute(linkData => CopyLink(trainList, "siren", linkData.HighestPatch, linkData.Url, buttonState.disc));
			}
		);
	}

	private void DrawBearButton() {
		var buttonState = GeneratorButton(
			"bear_button",
			Strings.BearButton,
			ButtonSize,
			ImDrawFlags.RoundCornersAll,
			Strings.BearButtonTooltip
		);

		if (!buttonState.gen) return;

		_chat.TaggedPrint("Generating Bear link...");
		IncrementTrackerMetric("bear", buttonState.disc);
		GenerateLinkAsync(
			train => _bearManager.GenerateBearLink(_playerState.WorldName(), train),
			(trainList, bearTrainLink) => {
				_chat.TaggedPrint($"Bear train link: {bearTrainLink.Url}");
				_chat.TaggedPrint($"Train admin password: {bearTrainLink.Password}");
				CopyLink(trainList, "bear", bearTrainLink.HighestPatch, bearTrainLink.Url, buttonState.disc);
			}
		);
	}

	private unsafe void DrawTurtleButtons() {
		var itemSpacing = ImGui.GetStyle().ItemSpacing;

		var turtCollabButtonSize = ButtonSize with {
			X = ImGuiHelpers.GetButtonSize(Strings.TurtleCollabButton).X
		};
		var turtButtonSize = (ButtonSize - turtCollabButtonSize - itemSpacing.YX()) with {
			Y = ButtonSize.Y
		};

		var buttonState = GeneratorButton(
			"turtle_button",
			Strings.TurtleButton,
			turtButtonSize,
			ImDrawFlags.RoundCornersLeft,
			_turtleManager.IsTurtleCollabbing ? Strings.TurtleButtonActiveCollabTooltip : Strings.TurtleButtonTooltip
		);
		if (buttonState.gen) {
			if (_turtleManager.IsTurtleCollabbing) {
				if (_huntHelperManager.Available) {
					PushLatestMobsToTurtle();
				}
				_chat.TaggedPrint("Getting Turtle session info...");
				IncrementTrackerMetric("turtle", buttonState.disc);
				GenerateLinkForTurtleCollab(buttonState.disc);
			} else {
				_chat.TaggedPrint("Generating Turtle link...");
				IncrementTrackerMetric("turtle", buttonState.disc);
				GenerateLinkAsync(
					train => _turtleManager.GenerateTurtleLink(_playerState.WorldName(), train),
					(trainList, turtleTrainLink) => {
						_chat.TaggedPrint($"Turtle train link: {turtleTrainLink.ReadonlyUrl}");
						_chat.TaggedPrint($"Turtle collaborate link: {turtleTrainLink.CollabUrl}");
						CopyLink(trainList, "turtle", turtleTrainLink.HighestPatch, turtleTrainLink.ReadonlyUrl, buttonState.disc);
					}
				);
			}
		}

		ImGui.SameLine();
		ImGui.SetCursorPosX(ImGui.GetCursorPosX() - itemSpacing.X + itemSpacing.Y);
		var collabColor = _turtleManager.IsTurtleCollabbing
			? *ImGui.GetStyleColorVec4(ImGuiCol.ButtonActive)
			: *ImGui.GetStyleColorVec4(ImGuiCol.Button);
		var turtleCollabPressed = ImGuiPlus
			.WithStyle(ImGuiCol.Button, collabColor)
			.Do(() => ImGuiPlus.ButtonEx(
					"turtle collab button",
					Strings.TurtleCollabButton,
					turtCollabButtonSize,
					ImDrawFlags.RoundCornersRight
				)
			);
		if (ImGui.IsItemHovered()) ImGuiPlus.CreateTooltip(Strings.TurtleCollabButtonTooltip);
		if (turtleCollabPressed.IsClicked) ImGui.OpenPopup("turtle collab popup");
	}

	private void DrawPrimeButton() {
		var buttonState = GeneratorButton(
			"prime_button",
			Strings.PrimeButton,
			ButtonSize,
			ImDrawFlags.RoundCornersAll,
			Strings.PrimeButtonTooltip
		);

		if (!buttonState.gen) return;

		_chat.TaggedPrint("Generating Prime link...");
		IncrementTrackerMetric("prime", buttonState.disc);
		GenerateLink(
			train => _primeManager.GenerateLink(train),
			(trainList, link) => {
				link
					.ForEachError(errorMessage => _chat.TaggedPrintError(errorMessage))
					.Value
					.Execute(linkData => CopyLink(trainList, "prime", linkData.HighestPatch, linkData.Url, buttonState.disc));
			}
		);
	}

	private void DrawTurtleCollabPopup() {
		var contentWidth = 1.5f * ButtonSize.X;
		ImGui.PushTextWrapPos(contentWidth);

		ImGuiPlus.Heading("SESSION", centered: true);

		ImGui.Checkbox("include name", ref _conf.IncludeNameInTurtleSession);
		ImGui.SameLine();
		ImGuiComponents.HelpMarker(
			"share your character name in the turtle session, so others can see that you contributed."
		);

		ImGui.Checkbox("include occupied spawns", ref _conf.IncludeOccupiedSpawnsInTurtleSession);
		ImGui.SameLine();
		ImGuiComponents.HelpMarker(
			"if a B-rank mark is spotted, mark that spawn location as 'occupied' in the scout tracker."
		);

		ImGui.BeginDisabled(!_turtleManager.IsTurtleCollabbing);
		if (ImGui.Button("LEAVE SESSION")) _turtleManager.LeaveCollabSession();
		ImGui.EndDisabled();

		ImGuiPlus.Separator();
		ImGuiPlus.Heading("NEW", centered: true);
		ImGui.TextWrapped("start a new scout session on turtle for other scouters to join and contribute to.");
		if (ImGui.Button("START NEW SESSION", ButtonSize with { X = contentWidth })) {
			IncrementTrackerMetric("turtle", false);
			IncrementTurtleCollabMetric("new");
			_turtleManager
				.GenerateTurtleLink(_playerState.WorldName(), new List<TrainMob>(), allowEmpty: true)
				.Then(result => result.Match(
						linkData => {
							_collabInput = $"{linkData.Slug}/{linkData.CollabPassword}";
							if (JoinTurtleCollabSession(_collabInput)) _closeTurtleCollabPopup = true;
						},
						errorMessage => _chat.TaggedPrintError(errorMessage)
					)
				);
		}
		if (ImGui.IsItemHovered())
			ImGuiPlus.CreateTooltip(
				"generate a link to a new session, and immediately join it so you can start contributing. share the link with other scouters so they can also contribute :3"
			);

		ImGuiPlus.Separator();
		ImGuiPlus.Heading("CONTRIBUTE", centered: true);
		ImGui.TextWrapped("contribute scouted marks to an existing turtle session.");
		ImGui.SetNextItemWidth(contentWidth - ImGuiHelpers.GetButtonSize("JOIN").X - ImGui.GetStyle().ItemSpacing.X);
		var linkInputted = ImGui.InputTextWithHint(
			"##",
			"https://scout.wobbuffet.net/scout/2WAZMI3DeZ/e5b2ede5",
			ref _collabInput,
			256,
			ImGuiInputTextFlags.AutoSelectAll | ImGuiInputTextFlags.EnterReturnsTrue
		);
		if (ImGui.IsItemHovered())
			ImGuiPlus.CreateTooltip("paste a collaborator link here and join the session to start contributing marks.");
		ImGui.SameLine();
		linkInputted = linkInputted || ImGui.Button("JOIN");
		if (linkInputted) {
			IncrementTrackerMetric("turtle", false);
			IncrementTurtleCollabMetric("join");
			if (JoinTurtleCollabSession(_collabInput)) _closeTurtleCollabPopup = true;
		}

		ImGui.PopTextWrapPos();
	}

	private (bool gen, bool disc) GeneratorButton(
		string strId,
		string label,
		Vector2 size,
		ImDrawFlags corners,
		string tooltip
	) {
		var buttonState = ImGuiPlus.ButtonEx(
			strId,
			label,
			size,
			corners,
			(int)ImGuiButtonFlags.MouseButtonLeft | (DiscordEnabled ? (int)ImGuiButtonFlags.MouseButtonRight : 0)
		);
		if (buttonState.IsHovered) ImGuiPlus.CreateTooltip(tooltip);

		return (buttonState.IsClicked, DiscordEnabled && _conf.DiscordEnableGenAltClick && buttonState.IsRightClicked);
	}

	private void DrawDiscordSection() {
		var (clicked, hovered, held) = DrawDiscordButton("disc_button");

		if (hovered) {
			ImGuiPlus.CreateTooltip("post the last generated link/text to discord");
		}

		if (clicked) {
			_postToDiscord = true;
			_log.Debug("discord pwease :3");
		}

		if (!_postToDiscord) return;

		if (_conf.DiscordSkipConfirmation) {
			_ = PostToDiscord(_latestGeneratedText);
		} else {
			ImGui.OpenPopup("discord_verify");
		}

		_postToDiscord = false;
	}

	private void DrawDiscordVerifyPopup() {
		using var popupOpen = ImRaii.PopupModal(
			"discord_verify",
			ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove
		);
		if (!popupOpen) return;

		var winSize = ImGui.GetWindowSize();
		var screenSize = ImGui.GetMainViewport().Size;
		ImGui.SetWindowPos((screenSize - winSize) * .5f, ImGuiCond.Always);

		var style = ImGui.GetStyle();
		var postText = _discordManager.GetPostText(_latestGeneratedText);
		var promptText = "Are you sure you want to post the above text to discord?";
		Vector2 textSize;
		Vector2 frameSize;

		using (ImRaii.PushFont(UiBuilder.MonoFont)) {
			textSize = ImGui.CalcTextSize(postText, wrapWidth: ImGui.GetFontSize() * 32);
			frameSize = textSize + style.WindowPadding * 2;
		}

		var buttonSize = ImGuiHelpers.GetButtonSize("___CANCEL___");
		var buttonsWidth = buttonSize.X * 2 + style.ItemSpacing.X;
		var promptSize = ImGui.CalcTextSize(promptText) + style.WindowPadding;
		frameSize.X = MathF.Max(MathF.Max(frameSize.X, buttonsWidth), promptSize.X);

		using (ImRaii.Child("post_text", frameSize, true, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar)) {
			using var _ = ImRaii.PushFont(UiBuilder.MonoFont);
			ImGui.TextWrapped(postText);
		}

		ImGui.Dummy(Vector2.Zero);
		ImGui.TextWrapped(promptText);

		ImGuiPlus.DrawApproveDenyButtons(
			buttonSize,
			"POST",
			"CANCEL",
			() => {
				_ = PostToDiscord(_latestGeneratedText);
				ImGui.CloseCurrentPopup();
			},
			() => ImGui.CloseCurrentPopup()
		);
	}

	private (bool clicked, bool hovered, bool held) DrawDiscordButton(string strId) {
		var nullReturn = (false, false, false);

		var window = ImGuiP.GetCurrentWindow();
		if (window.SkipItems)
			return nullReturn;

		var id = ImGui.GetID(strId);
		var style = ImGui.GetStyle();
		var screenPos = window.DC.CursorPos;
		var boundingBox = new ImRect(screenPos, screenPos + ButtonSize);
		var textArea = new ImRect(boundingBox.Min + style.FramePadding, boundingBox.Max - style.FramePadding);

		var clicked = ImGui.Button($"##{strId}", ButtonSize);
		var hovered = ImGui.IsItemHovered();
		var held = ImGui.IsItemActive();

		var textSize = ImGui.CalcTextSize("post to");
		var logoSize = _discordManager.IconFg.Size;
		var logoScaleFactor = 0.8f * textSize.Y / logoSize.Y;
		logoSize *= logoScaleFactor;
		var gapSize = V2(34, 0) * logoScaleFactor;
		var totalSize = (textSize + logoSize + gapSize) with { Y = textSize.Y };

		var textPos = textArea.GetCenter() - V2(totalSize.X / 2, textSize.Y / 2);
		var logoPos = (textPos + textSize + gapSize) with { Y = textArea.GetCenter().Y - logoSize.Y / 2 };
		var textColor = ImGui.GetColorU32(ImGuiCol.Text);
		ImGuiP.RenderTextClipped(textPos, textPos + textSize, "post to", textSizeIfKnown: textSize, clipRect: boundingBox);
		ImGui.GetWindowDrawList().AddImage(
			_discordManager.IconFg.Handle,
			logoPos,
			logoPos + logoSize,
			Vector2.Zero,
			Vector2.One,
			textColor
		);

		return (clicked, hovered, held);
	}

	private void DrawMetricsConsentPopup() {
		var analyticsPopupTitle = Strings.AnalyticsConsentModalTitle;

		if (!ImGui.IsPopupOpen(analyticsPopupTitle) && !_conf.OtlpConsentPopupSeen)
			ImGui.OpenPopup(analyticsPopupTitle);

		ImGuiPlus.WithStyle(ImGuiStyleVar.WindowPadding, ImGuiHelpers.GlobalScale * V2(20, 12)).Do(() => {
				using var popup = ImRaii.PopupModal(
					analyticsPopupTitle,
					ImGuiWindowFlags.NoMove | ImGuiWindowFlags.AlwaysAutoResize
				);
				if (!popup) return;

				var viewportSize = ImGui.GetWindowViewport().Size;
				var windowSize = ImGui.GetWindowSize();
				ImGui.SetWindowPos((viewportSize - windowSize) / 2);

				using (ImRaii.TextWrapPos(viewportSize.X / 4)) {
					ImGuiPlus.MultiParagraphText(Strings.AnalyticsConsentModalText.Split("\n"));
				}

				ImGuiPlus.ParagraphSpacing();

				ImGuiPlus.DrawApproveDenyButtons(
					ImGuiHelpers.GetButtonSize($"___{Strings.AnalyticsConsentModalButtonReject}___"),
					Strings.AnalyticsConsentModalButtonApprove,
					Strings.AnalyticsConsentModalButtonReject,
					() => {
						_conf.OtlpCollectMetrics = true;
						_conf.OtlpConsentPopupSeen = true;
						_conf.Save();
						ImGui.CloseCurrentPopup();
					},
					() => {
						_conf.OtlpCollectMetrics = false;
						_conf.OtlpConsentPopupSeen = true;
						_conf.Save();
						ImGui.CloseCurrentPopup();
					}
				);
			}
		);
	}

	private bool JoinTurtleCollabSession(string collabLink) {
		var collabInfo = _turtleManager.JoinCollabSession(collabLink);

		_collabLink = "";
		collabInfo
			.Match(
				sessionInfo => {
					_collabLink = $"{_conf.TurtleBaseUrl}{_conf.TurtleTrainPath}/{sessionInfo.slug}/{sessionInfo.password}";
					_chat.TaggedPrint($"joined turtle session: {_collabLink}");
					_alreadyContributedMobs.Clear();
					ImGui.SetClipboardText(_collabLink);
					_chat.TaggedPrint($"copied turtle link to clipboard.");
				},
				() => _chat.TaggedPrintError($"failed to parse collab link. please ensure it is a valid link.\n{collabLink}")
			);

		return collabInfo.HasValue;
	}

	private void PushLatestMobsToTurtle() {
		GetTrainMobs(out _)
			.Map(train => {
					var trainSet = train.ToHashSet();
					trainSet.RemoveWhere(mob => _alreadyContributedMobs.Contains(mob.GetHashCode()));
					return trainSet.AsList();
				}
			)
			.Tap(train => _chat.TaggedPrint($"pushing {train.Count} new marks to: {_collabInput}"))
			.Bind(train => _turtleManager.UpdateCurrentSession(train)
				.Then(updateStatus => {
						if (updateStatus == TurtleHttpStatus.NoSupportedMobs)
							_chat.TaggedPrint("no mobs supported by turtle were in the newest batch of mobs.");

						return updateStatus is TurtleHttpStatus.Success or TurtleHttpStatus.NoSupportedMobs
							? Result.Success<IList<TrainMob>, string>(train)
							: "an error occurred while trying to update the marks in the current turtle session. please try again later.";
					}
				)
			)
			.Match(
				train => {
					train.ForEach(mob => _alreadyContributedMobs.Add(mob.GetHashCode()));
					_chat.TaggedPrint("turtle session updated!");
				},
				errorMessage => _chat.TaggedPrintError(errorMessage)
			)
			.ContinueWith(task => {
					if (task.IsCompletedSuccessfully) return;
					_log.Error(task.Exception, "uncaught exception when updating turtle session.");
				}
			);
	}

	private void GenerateLinkForTurtleCollab(bool postToDiscord) {
		_turtleManager
			.GetCollabSessionInfo()
			.Then(result => result
				.Match(
					info => {
						var mobsByExpansion = info.MobCounts.MobsByExpansion;
						var sessionMobs =
							mobsByExpansion.IsEmpty()
								? (Patch.DT, 0)
								: mobsByExpansion
									.SelectEntries((k, v) => (patch: k.AsPatch(), count: v))
									.MaxBy(entry => entry.patch);
						CopyLink(
							(int)sessionMobs.count,
							"turtle",
							sessionMobs.patch,
							info.ReadonlyUrl,
							postToDiscord
						);
					},
					_ => _chat.TaggedPrintError("failed to retrieve info about the current turtle session.")
				)
			);
	}

	private void GenerateLink<T>(
		Func<List<TrainMob>, AccumulatedResults<T, string>> linkGenerator,
		Action<IList<TrainMob>, AccumulatedResults<T, string>> onSuccess
	) {
		GetTrainMobs(out var trainList)
			.Map(linkGenerator)
			.Match(
				link => onSuccess(trainList, link),
				errorMessage => _chat.TaggedPrintError(errorMessage)
			);
	}

	private void GenerateLinkAsync<T>(
		Func<List<TrainMob>, Task<Result<T, string>>> linkGenerator,
		Action<IList<TrainMob>, T> onSuccess
	) {
		GetTrainMobs(out var trainList)
			.Bind(linkGenerator)
			.Match(
				link => onSuccess(trainList, link),
				errorMessage => { _chat.TaggedPrintError(errorMessage); }
			);
	}

	private Result<List<TrainMob>, string> GetTrainMobs(out IList<TrainMob> trainList) {
		var obtainedTrain = new List<TrainMob>();
		var result = _huntHelperManager
			.GetTrainList()
			.Ensure(
				train => train.IsNotEmpty(),
				"No mobs in the train :T"
			)
			.Tap(mobs => obtainedTrain = mobs);
		trainList = obtainedTrain.AsList();
		return result;
	}

	private void CopyLink(
		IList<TrainMob> trainList,
		string tracker,
		Patch highestPatch,
		string link,
		bool postToDiscord
	) =>
		CopyLink(trainList.Count, tracker, highestPatch, link, postToDiscord);

	private async void CopyLink(
		int numMobs,
		string tracker,
		Patch highestPatch,
		string link,
		bool postToDiscord
	) {
		if (_isCopyModeFullText) {
			var fullText = await _framework.RunOnFrameworkThread(() => FormatTemplate(
					_conf.CopyTemplate,
					numMobs,
					tracker,
					_playerState.WorldName(),
					highestPatch,
					link
				)
			);
			ImGui.SetClipboardText(fullText);
			_chat.TaggedPrint($"Copied full text to clipboard: {fullText}");
			_latestGeneratedText = fullText;
		} else {
			ImGui.SetClipboardText(link);
			_chat.TaggedPrint($"Copied link to clipboard: {link}");
			_latestGeneratedText = link;
		}

		_postToDiscord = postToDiscord;
	}

	private void IncrementTrackerMetric(string tracker, bool postToDiscord) {
		_metricsManager.IncrementTrackerUsage(tracker, _isCopyModeFullText, postToDiscord);
	}

	private void IncrementTurtleCollabMetric(string mode) {
		_metricsManager.IncrementTurtleCollab(mode);
	}

	private async Task PostToDiscord(string msg) {
		_metricsManager.IncrementDiscordPost(_conf);
		await _discordManager.PostToDiscord(msg)
			.ContinueWith(task => {
					if (task.IsCompletedSuccessfully) _chat.TaggedPrint("Posted to Discord");
					else _chat.TaggedPrintError("Failed to post to Discord");
				}
			);
	}
}
