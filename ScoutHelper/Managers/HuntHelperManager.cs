using CSharpFunctionalExtensions;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using ScoutHelper.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DitzyExtensions.Collection;
using ScoutHelper.Utils;
using static DitzyExtensions.MathUtils;

namespace ScoutHelper.Managers;

public class HuntHelperManager : IDisposable {
	private const uint SupportedVersion = 1;

	private readonly IPluginLog _log;
	private readonly IChatGui _chat;
	private readonly TurtleManager _turtleManager;
	private readonly ICallGateSubscriber<uint> _cgGetVersion;
	private readonly ICallGateSubscriber<uint, bool> _cgEnable;
	private readonly ICallGateSubscriber<bool> _cgDisable;
	private readonly ICallGateSubscriber<List<TrainMob>> _cgGetTrainList;
	private readonly ICallGateSubscriber<TrainMob, bool> _cgMarkSeen;

#if DEBUG
	public bool DebugTrain = false;
#endif

	public bool Available { get; private set; } = false;

	public HuntHelperManager(
		IDalamudPluginInterface pluginInterface,
		IPluginLog log,
		IChatGui chat,
		TurtleManager turtleManager
	) {
		_log = log;
		_chat = chat;
		_turtleManager = turtleManager;

		_cgGetVersion = pluginInterface.GetIpcSubscriber<uint>("HH.GetVersion");
		_cgEnable = pluginInterface.GetIpcSubscriber<uint, bool>("HH.Enable");
		_cgDisable = pluginInterface.GetIpcSubscriber<bool>("HH.Disable");
		_cgGetTrainList = pluginInterface.GetIpcSubscriber<List<TrainMob>>("HH.GetTrainList");
		_cgMarkSeen = pluginInterface.GetIpcSubscriber<TrainMob, bool>("HH.channel.MarkSeen");

		CheckVersion();
		_cgEnable.Subscribe(OnEnable);
		_cgDisable.Subscribe(OnDisable);
		//_cgMarkSeen.Subscribe(OnMarkSeen);
	}

	public void Dispose() {
		_cgEnable.Unsubscribe(OnEnable);
		_cgDisable.Unsubscribe(OnDisable);
		_cgMarkSeen.Unsubscribe(OnMarkSeen);
	}

	private void OnEnable(uint version) {
		CheckVersion(version);
	}

	private void OnDisable() {
		_log.Info("Hunt Helper IPC has been disabled. Disabling support.");
		Available = false;
	}

	private void CheckVersion(uint? version = null) {
		try {
			version ??= _cgGetVersion.InvokeFunc();
			if (version == SupportedVersion) {
				_log.Info("Hunt Helper IPC version {0} detected. Enabling support.", version);
				Available = true;
			} else {
				_log.Warning(
					"Hunt Helper IPC version {0} required, but version {1} detected. Disabling support.",
					SupportedVersion,
					version
				);
				Available = false;
			}
		} catch (IpcNotReadyError) {
			_log.Info("Hunt Helper is not yet available. Disabling support until it is.");
			Available = false;
		}
	}

	private void OnMarkSeen(TrainMob mark) {
		_turtleManager.OnMarkSeen(mark);
	}

	public Result<List<TrainMob>, string> GetTrainList() {
#if DEBUG
		if (DebugTrain) {
			_log.Debug("Returning debug train from Hunt Helper.");
			var debugTrain = new[] {
					(13436, 1192, V2(19, 20)),
					(13435, 1192, V2(4, 29)),
					(13158, 1191, V2(14, 26)),
					(12692, 1189, V2(23, 14)),
					(8906, 813, V2(12, 12)),
					(8907, 813, V2(14, 25)),
					(8655, 816, V2(8, 27)),
				}.SelectEntries((mobId, territoryId, pos) =>
					new TrainMob("", (uint)mobId, (uint)territoryId, 0, null, pos, false, DateTime.Now)
				)
				.AsList();
			return new List<TrainMob>(debugTrain);
		}
#endif

		if (!Available) {
			return "Hunt Helper is not currently available ;-;";
		}

		try {
			return _cgGetTrainList.InvokeFunc();
		} catch (IpcNotReadyError) {
			_log.Warning(
				"Hunt Helper appears to have disappeared ;-;. Can't get the train data ;-;. Disabling support until it comes back."
			);
			Available = false;
			return "Hunt Helper has disappeared from my sight ;-;";
		} catch (IpcError e) {
			const string message = "Hmm...something unexpected happened while retrieving train data from Hunt Helper :T";
			_log.Error(e, message);
			return message;
		}
	}
}
