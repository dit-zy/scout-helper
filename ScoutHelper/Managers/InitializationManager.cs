using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using Dalamud.Plugin.Services;
using DitzyExtensions;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using ScoutHelper.Config;
using ScoutHelper.Utils;
using XIVHuntUtils.Managers;
using XIVHuntUtils.Models;
using XIVHuntUtils.Utils;
using static ScoutHelper.Utils.Utils;

namespace ScoutHelper.Managers;

/**
 * A manager for initializing system components that require it *after*
 * dependency injection is stood up. It is safe to assume that this manager
 * was run before any other components are used.
 */
public class InitializationManager {
	private readonly IPluginLog _log;
	private readonly IChatGui _chat;
	private readonly Configuration _conf;
	private readonly ITerritoryManager _territoryManager;

	public bool InitializedInstances { get; private set; } = false;

	public InitializationManager(
		IPluginLog log,
		IChatGui chat,
		Configuration conf,
		ITerritoryManager territoryManager,
		// mobManager is unused, but including it in the constructor forces it to be
		// initialized right away, rather than waiting for a dependant to be used.
		IMobManager mobManager
	) {
		_log = log;
		_chat = chat;
		_conf = conf;
		_territoryManager = territoryManager;
	}

	public void InitializeNecessaryComponents() {
		InitializeTerritoryIds();
		InitializeTerritoryInstances();
	}

	private void InitializeTerritoryIds() =>
		TerritoryExtensions.SetTerritoryIdMaps(_territoryManager);

	private void InitializeTerritoryInstances() {
		FetchTerritoryInstances();
	}

	public Task<Result<IDictionary<Territory, uint>, string>> FetchTerritoryInstances() {
		var fetchUrl = _conf.InstancesWebFetchUrl;
		_log.Debug($"pulling latest instances from: {fetchUrl}");

		return XivUtils
			.WebGetCurrentInstanceNumbers(_log, fetchUrl)
			.Then(result => result
				.Tap(instances => {
						var retrievedLatestInstances = instances.AsPairs().ToArray();

						var patchUpdateNotYetApplied = !ActualValuesEqualBecauseMicrosoftHasBrainDamage(
							_conf.LatestPatchInstances,
							retrievedLatestInstances
						);
						_log.Info("patch instances have a new update: {0}", patchUpdateNotYetApplied);

						var territoryUpdates = EnumExtensions.GetEnumValues<Territory>()
							.Select(territory => (territory, 1U))
							.AsDict()
							.With(retrievedLatestInstances)
							.SelectMaybe(entry =>
								_territoryManager
									.FindTerritoryId(entry.Key.Name())
									.Map(territoryId => (territoryId, instances: entry.Value))
							)
							.Where(map => patchUpdateNotYetApplied || !_conf.Instances.ContainsKey(map.territoryId))
							.AsList();

						_territoryManager
							.GetTerritoryIds()
							.SelectEntries((_, territoryId) => (territoryId, instances: 1U))
							.AsDict()
							.Update(territoryUpdates)
							.UseToUpdate(_conf.Instances);

						if (patchUpdateNotYetApplied)
							_conf.LatestPatchInstances = retrievedLatestInstances;
						_conf.Save();

						TerritoryExtensions.SetTerritoryInstanceMap(_conf.Instances.AsPairs());

						InitializedInstances = true;

						_log.Info("instances updated successfully.");
					}
				)
				.TapError(error => {
						_log.Error(error, $"Error retrieving instance counts from: {fetchUrl}");
						_chat.TaggedPrintError(
							"failed to fetch instances. check the logs for details and try again from the settings."
						);
					}
				)
			);
	}
}
