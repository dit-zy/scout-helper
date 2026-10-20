using System.Linq;
using CSharpFunctionalExtensions;
using Dalamud.Plugin.Services;
using DitzyExtensions;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using ScoutHelper.Config;
using XIVHuntUtils;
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
	private readonly Configuration _conf;
	private readonly ITerritoryManager _territoryManager;

	public InitializationManager(
		IPluginLog log,
		Configuration conf,
		ITerritoryManager territoryManager,
		// mobManager is unused, but including it in the constructor forces it to be
		// initialized right away, rather than waiting for a dependant to be used.
		IMobManager mobManager
	) {
		_log = log;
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
		_log.Debug("pulling latest instances from the web...");

		XivUtils
			.WebGetCurrentInstanceNumbers(_log, WebConstants.InstanceCountWebFileUrl)
			.Then(instances => {
					var retrievedLatestInstances = instances.AsPairs().ToArray();

					var patchUpdateNotYetApplied = !ActualValuesEqualBecauseMicrosoftHasBrainDamage(
						_conf.LatestPatchInstances,
						retrievedLatestInstances
					);
					_log.Info("patch instances updated since last update: {0}", patchUpdateNotYetApplied);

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

					_log.Info("instances updated successfully.");
				}
			)
			.Else(exception => {
					_log.Error(exception, "Error retrieving instance counts from the web.");
					return exception;
				}
			);
	}
}
