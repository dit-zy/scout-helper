using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using static DitzyExtensions.MathUtils;

// ReSharper disable MemberHidesStaticFromOuterClass

namespace ScoutHelper.Windows;

public static class ImGuiPlus {
	public static readonly string BulletChar = "▪";

	#region wrappers

	private static readonly Stack<Vector2> CursorPosStack = new(4);

	public static Vector2 WithCursorPos(Action<Vector2> action) =>
		WithCursorPos<object?>(cursorPos => {
				action.Invoke(cursorPos);
				return null;
			}
		).finalCursorPos;

	public static (Vector2 finalCursorPos, T result) WithCursorPos<T>(Func<T> function) =>
		WithCursorPos<T>(_ => function.Invoke());

	public static (Vector2 finalCursorPos, T result) WithCursorPos<T>(Func<Vector2, T> function) {
		var startingCursorPos = PushCursorPos();
		Vector2 finalCursorPos;
		T result;
		try {
			result = function.Invoke(startingCursorPos);
		} finally {
			finalCursorPos = PopCursorPos();
		}
		return (finalCursorPos, result);
	}

	public static Vector2 PushCursorPos() {
		var cursorPos = ImGui.GetCursorPos();
		CursorPosStack.Push(cursorPos);
		return cursorPos;
	}

	public static Vector2 PopCursorPos() {
		var finalCursorPos = ImGui.GetCursorPos();
		ImGui.SetCursorPos(CursorPosStack.Pop());
		return finalCursorPos;
	}

	public class StyleWrapper {
		private readonly List<Action> _styleSetups = new();
		private readonly List<Action> _styleTeardowns = new();

		public void Do(Action drawAction) =>
			Do(drawAction.AsFunc());

		public T Do<T>(Func<T> drawAction) {
			var setupsApplied = 0;
			try {
				_styleSetups.ForEach(setup => {
						setup();
						setupsApplied += 1;
					}
				);
				return drawAction();
			} finally {
				_styleTeardowns
					.Take(setupsApplied)
					.Reverse()
					.ForEach(teardown => teardown());
			}
		}

		public StyleWrapper WithStyle(ImGuiCol style, Vector4 value) =>
			WithStyle((style, value));

		public StyleWrapper WithStyle(params (ImGuiCol, Vector4)[] styles) =>
			WithStyle((IEnumerable<(ImGuiCol, Vector4)>)styles);

		public StyleWrapper WithStyle(IEnumerable<(ImGuiCol, Vector4)> styles) {
			var styleCount = 0;
			_styleSetups.Add(() =>
				styles.ForEach(style => {
						ImGui.PushStyleColor(style.Item1, style.Item2);
						styleCount += 1;
					}
				)
			);
			_styleTeardowns.Add(() => ImGui.PopStyleColor(styleCount));
			return this;
		}

		public StyleWrapper WithStyle(ImGuiStyleVar style, Vector2 value) =>
			WithStyle((style, value));

		public StyleWrapper WithStyle(params (ImGuiStyleVar, Vector2)[] styles) =>
			WithStyle((IEnumerable<(ImGuiStyleVar, Vector2)>)styles);

		public StyleWrapper WithStyle(IEnumerable<(ImGuiStyleVar, Vector2)> styles) {
			var styleCount = 0;
			_styleSetups.Add(() =>
				styles.ForEach(style => {
						ImGui.PushStyleVar(style.Item1, style.Item2);
						styleCount += 1;
					}
				)
			);
			_styleTeardowns.Add(() => ImGui.PopStyleVar(styleCount));
			return this;
		}

		public StyleWrapper WithStyle(ImGuiStyleVar style, float value) =>
			WithStyle((style, value));

		public StyleWrapper WithStyle(params (ImGuiStyleVar, float)[] styles) =>
			WithStyle((IEnumerable<(ImGuiStyleVar, float)>)styles);

		public StyleWrapper WithStyle(IEnumerable<(ImGuiStyleVar, float)> styles) {
			var styleCount = 0;
			_styleSetups.Add(() =>
				styles.ForEach(style => {
						ImGui.PushStyleVar(style.Item1, style.Item2);
						styleCount += 1;
					}
				)
			);
			_styleTeardowns.Add(() => ImGui.PopStyleVar(styleCount));
			return this;
		}
	}

	public static StyleWrapper WithStyle(ImGuiCol style, Vector4 value) =>
		new StyleWrapper().WithStyle((style, value));

	public static StyleWrapper WithStyle(params (ImGuiCol, Vector4)[] styles) =>
		new StyleWrapper().WithStyle(styles);

	public static StyleWrapper WithStyle(IEnumerable<(ImGuiCol, Vector4)> styles) =>
		new StyleWrapper().WithStyle(styles);

	public static StyleWrapper WithStyle(ImGuiStyleVar style, Vector2 value) =>
		new StyleWrapper().WithStyle((style, value));

	public static StyleWrapper WithStyle(params (ImGuiStyleVar, Vector2)[] styles) =>
		new StyleWrapper().WithStyle(styles);

	public static StyleWrapper WithStyle(IEnumerable<(ImGuiStyleVar, Vector2)> styles) =>
		new StyleWrapper().WithStyle(styles);

	public static StyleWrapper WithStyle(ImGuiStyleVar style, float value) =>
		new StyleWrapper().WithStyle((style, value));

	public static StyleWrapper WithStyle(params (ImGuiStyleVar, float)[] styles) =>
		new StyleWrapper().WithStyle(styles);

	public static StyleWrapper WithStyle(IEnumerable<(ImGuiStyleVar, float)> styles) =>
		new StyleWrapper().WithStyle(styles);

	#endregion

	public static float ScaledFontSize() => 4 * MathF.Pow(ImGui.GetFontSize(), 0.6f);

	public static void Separator() {
		var dummySize = new Vector2(0, ImGui.GetStyle().FramePadding.Y);
		ImGui.Dummy(dummySize);
		ImGui.Separator();
		ImGui.Dummy(dummySize);
	}

	public static void ParagraphSpacing() {
		ImGui.Dummy(V2(0, 0.50f * ImGui.GetFontSize()));
	}

	public static void MultiParagraphText(params string[] text) {
		text.ForEach((paragraph, i) => {
				if (0 < i) ParagraphSpacing();
				ImGui.TextWrapped(paragraph);
			}
		);
	}

	public static void CreateTooltip(string text, float width = 12f) {
		ImGui.BeginTooltip();
		ImGui.PushTextWrapPos(ImGui.GetFontSize() * width);
		ImGui.TextUnformatted(text);
		ImGui.PopTextWrapPos();
		ImGui.EndTooltip();
	}

	public static void Heading(string text, float scale = 1.25f, bool centered = false) {
		var font = ImGui.GetFont();
		var originalScale = font.Scale;
		font.Scale *= scale;
		ImGui.PushFont(font);
		if (centered) ImGuiHelpers.CenteredText(text);
		else ImGui.Text(text);
		font.Scale = originalScale;
		ImGui.PopFont();
	}

	public static bool ClickableHelpMarker(string helpText, float width = 20f) =>
		ClickableHelpMarker(() => ImGui.TextUnformatted(helpText), width);

	public static bool ClickableHelpMarker(Action tooltipContents, float width = 20f) {
		ImGui.SameLine();

		var originalScale = UiBuilder.IconFont.Scale;
		UiBuilder.IconFont.Scale *= 0.60f;
		ImGui.PushFont(UiBuilder.IconFont);
		ImGui.TextDisabled(FontAwesomeIcon.Question.ToIconString());
		UiBuilder.IconFont.Scale = originalScale;
		ImGui.PopFont();

		var clicked = ImGui.IsItemClicked();

		if (ImGui.IsItemHovered()) {
			ImGui.BeginTooltip();
			ImGui.PushTextWrapPos(ImGui.GetFontSize() * width);
			tooltipContents.Invoke();
			ImGui.PopTextWrapPos();
			ImGui.EndTooltip();
		}

		return clicked;
	}

	public static void BulletedList(string tableId, IList<string> entries) {
		WithStyle(ImGuiStyleVar.CellPadding, V2(0, 0)).Do(() => {
				if (!ImGui.BeginTable(tableId, 2, ImGuiTableFlags.SizingFixedFit))
					return;
				ImGui.TableSetupColumn("dot", ImGuiTableColumnFlags.WidthFixed);
				ImGui.TableSetupColumn("content", ImGuiTableColumnFlags.WidthStretch);

				entries.ForEach(entry => {
						ImGui.TableNextRow();
						ImGui.TableNextColumn();
						ImGui.Text(BulletChar);

						ImGui.TableNextColumn();
						ImGui.TextWrapped(entry);
					}
				);

				ImGui.EndTable();
			}
		);
	}

	public static void DrawApproveDenyButtons(
		Vector2 buttonSize,
		string approveLabel,
		string denyLabel,
		Action approveAction,
		Action denyAction
	) {
		var buttonsWidth = buttonSize.X * 2 + ImGui.GetStyle().ItemSpacing.X;
		ImGuiHelpers.CenterCursorFor(buttonsWidth);
		WithStyle(
			(ImGuiCol.Button, ImGuiColors.ErrorForeground),
			(ImGuiCol.ButtonHovered, ImGuiColors.ErrorForeground),
			(ImGuiCol.ButtonActive, ImGuiColors.ErrorBackground)
		).Do(() => {
				if (ImGui.Button(denyLabel, buttonSize)) {
					denyAction();
				}
			}
		);

		ImGui.SameLine();
		WithStyle(
			(ImGuiCol.Button, ImGuiColors.SuccessForeground),
			(ImGuiCol.ButtonHovered, ImGuiColors.SuccessForeground),
			(ImGuiCol.ButtonActive, ImGuiColors.SuccessBackground)
		).Do(() => {
				if (ImGui.Button(approveLabel, buttonSize)) {
					approveAction();
				}
			}
		);
	}

	public static bool ToggleBar(string strId, ref uint selection, Vector2 size, params string[] labels) {
		var newSelection = selection;
		var buttonSize = size with { X = size.X / labels.Length };

		var buttonConfigs = labels.Select(label => (label, cornerFlags: ImDrawFlags.RoundCornersNone)).ToArray();
		buttonConfigs[0].cornerFlags = ImDrawFlags.RoundCornersLeft;
		buttonConfigs[^1].cornerFlags = ImDrawFlags.RoundCornersRight;

		buttonConfigs.ForEach((buttonConfig, i) => {
				if (0 < i) ImGui.SameLine(0, 0);
				ToggleBarButton(buttonConfig.label, (uint)i, ref newSelection, buttonSize, buttonConfig.cornerFlags);
			}
		);

		var selectionChanged = newSelection != selection;
		selection = newSelection;
		return selectionChanged;
	}

	private static unsafe bool ToggleBarButton(
		string label,
		uint buttonIndex,
		ref uint selection,
		Vector2 size,
		ImDrawFlags imDrawFlags
	) {
		var selected = selection == buttonIndex;

		var baseButtonColor = *ImGui.GetStyleColorVec4(ImGuiCol.Button);
		var baseButtonColorActive = *ImGui.GetStyleColorVec4(ImGuiCol.ButtonActive);
		var baseButtonColorHovered = *ImGui.GetStyleColorVec4(ImGuiCol.ButtonHovered);

		var buttonColor = selected ? baseButtonColorActive : baseButtonColor;
		var buttonColorHovered = selected ? baseButtonColorActive : baseButtonColorHovered with { W = 0.4f };

		using var scopedColor1 = ImRaii.PushColor(ImGuiCol.Button, buttonColor);
		using var scopedColor2 = ImRaii.PushColor(ImGuiCol.ButtonHovered, buttonColorHovered);

		var pressed = ButtonEx(label, label, size, imDrawFlags);

		if (pressed.IsClicked) selection = buttonIndex;

		return pressed.IsClicked;
	}

	public static ButtonState ButtonEx(
		string strId,
		string label,
		Vector2 size,
		ImDrawFlags corners = ImDrawFlags.RoundCornersAll,
		int buttonMask = (int)ImGuiButtonFlags.MouseButtonDefault
	) =>
		ButtonEx(
			strId,
			size,
			corners,
			buttonMask,
			bbox => {
				var textSize = ImGui.CalcTextSize(label);
				ImGuiP.RenderTextClipped(bbox.Min, bbox.Max, label, textSize, ImGui.GetStyle().ButtonTextAlign, bbox);
			}
		);

	public static ButtonState ButtonEx(
		string strId,
		Vector2 size,
		ImDrawFlags corners,
		int buttonMask,
		Action<ImRect> contentAction
	) {
		var window = ImGuiP.GetCurrentWindow();
		if (window.SkipItems)
			return ButtonState.None;

		var id = ImGui.GetID(strId);
		var style = ImGui.GetStyle();
		var screenPos = window.DC.CursorPos;
		var boundingBox = new ImRect(screenPos, screenPos + size);
		var contentArea = new ImRect(boundingBox.Min + style.FramePadding, boundingBox.Max - style.FramePadding);

		ImGuiP.ItemSize(boundingBox);
		if (!ImGuiP.ItemAdd(boundingBox, id))
			return ButtonState.None;

		var clicked = 0;
		var hovered = false;
		var held = 0;

		var h = false;
		var c = ImGuiP.ButtonBehavior(boundingBox, id, ref hovered, ref h, ImGuiButtonFlags.MouseButtonMask);

		CheckButton(ImGuiButtonFlags.MouseButtonLeft, ImGuiMouseButton.Left);
		CheckButton(ImGuiButtonFlags.MouseButtonMiddle, ImGuiMouseButton.Middle);
		CheckButton(ImGuiButtonFlags.MouseButtonRight, ImGuiMouseButton.Right);

		var col = ImGui.GetColorU32(held != 0 ? ImGuiCol.ButtonActive : hovered ? ImGuiCol.ButtonHovered : ImGuiCol.Button);
		ImGui.GetWindowDrawList().AddRectFilled(boundingBox.Min, boundingBox.Max, col, style.FrameRounding, corners);

		contentAction(contentArea);

		return new ButtonState(clicked, hovered, held);

		void CheckButton(ImGuiButtonFlags pattern, ImGuiMouseButton button) {
			held |= buttonMask & ((h ? 1 : 0) * (int)pattern * (ImGui.IsMouseDown(button) ? 1 : 0));
			clicked |= buttonMask & ((c ? 1 : 0) * (int)pattern * (ImGui.IsMouseReleased(button) ? 1 : 0));
		}
	}

	public record ButtonState(int Clicked, bool Hovered, int Held) {
		public static readonly ButtonState None = new ButtonState(0, false, 0);

		public bool IsClicked => Clicked != 0;
		public bool IsLeftClicked => (Clicked & (int)ImGuiButtonFlags.MouseButtonLeft) != 0;
		public bool IsMiddleClicked => (Clicked & (int)ImGuiButtonFlags.MouseButtonMiddle) != 0;
		public bool IsRightClicked => (Clicked & (int)ImGuiButtonFlags.MouseButtonRight) != 0;
		public bool IsHovered => Hovered;
		public bool IsHeld => Held != 0;
	}
}
