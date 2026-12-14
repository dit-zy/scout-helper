using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using CSharpFunctionalExtensions;
using Dalamud.Plugin.Services;
using DitzyExtensions;
using DitzyExtensions.Collection;
using DitzyExtensions.Functional;
using LZStringCSharp;
using Newtonsoft.Json;
using ScoutHelper.Config;
using ScoutHelper.Models;
using ScoutHelper.Models.Json;
using ScoutHelper.Utils;
using XIVHuntUtils.Managers;
using XIVHuntUtils.Models;
using TrainMob = ScoutHelper.Models.TrainMob;

namespace ScoutHelper.Managers;

using TerritorySpawnsDict = IDictionary<uint, IList<PrimeSpawnPoint>>;

public class PrimeManager {
	private readonly IPluginLog _log;
	private readonly Configuration _conf;

	private readonly IDictionary<uint, IList<PrimeSpawnPoint>> _spawnPoints;
	private readonly IDictionary<uint, uint> _mobIndexes;

	public PrimeManager(
		IPluginLog log,
		Configuration conf,
		ScoutHelperOptions options,
		ITerritoryManager territoryManager,
		IMobManager mobManager
	) {
		_log = log;
		_conf = conf;

		(_spawnPoints, _mobIndexes) = LoadData(options.PrimeDataFile, territoryManager, mobManager);
	}

	public AccumulatedResults<Maybe<(string Url, Patch HighestPatch)>, string> GenerateLink(
		IList<TrainMob> mobList
	) {
		_log.Debug("Generating a prime link for mob list: {0}", mobList);

		var patches = mobList
			.Where(mob => _spawnPoints.ContainsKey(mob.TerritoryId) && _mobIndexes.ContainsKey(mob.MobId))
			.Select(mob => mob.TerritoryId.AsTerritory().ContainingPatch())
			.Distinct()
			.Order()
			.AsList();

		_log.Debug("Patches represented in mob list: {0}", patches);

		if (patches.IsEmpty())
			return AccumulatedResults.From(
				Maybe<(string, Patch)>.None,
				"No mobs in the train are supported by Prime Hunts ;-;"
			);

		var primeMarksString = mobList
			.SelectMaybe(mob => GetNearestSpawnPoint(mob.TerritoryId, mob.Position)
				.SelectMany(nearestSpawn => _mobIndexes
					.MaybeGet(mob.MobId)
					.Select(mobIx => (id: nearestSpawn.Id, ix: mobIx, inst: mob.Instance.GetValueOrDefault(0U)))
				)
			)
			.Select(primeMarkInfo => {
					var index = 0 < primeMarkInfo.ix ? $",{primeMarkInfo.ix}" : "";
					var instance = 0 < primeMarkInfo.inst ? $";{primeMarkInfo.ix}" : "";
					return $"{primeMarkInfo.id}{index}{instance}";
				}
			)
			.Join("|");

		var encodedStr = EncodeMarks($"{primeMarksString}$");

		return Maybe.From(($"{_conf.PrimeBaseUrl}{encodedStr}", patches.Last()));
	}

	private Maybe<PrimeSpawnPoint> GetNearestSpawnPoint(
		uint territoryId,
		Vector2 pos
	) =>
		_spawnPoints
			.MaybeGet(territoryId)
			.SelectMany(spawnPoints => Maybe.From(
					spawnPoints.MinBy(spawnPoint => (spawnPoint.Pos - pos).LengthSquared())!
				)
			);

	private string EncodeMarks(string marksStr) {
		_log.Debug($"Encodeing marks: {marksStr}");
		return LZString.CompressToEncodedURIComponent(marksStr);
	}

	private (TerritorySpawnsDict, IDictionary<uint, uint>) LoadData(
		string dataFilePath,
		ITerritoryManager territoryManager,
		IMobManager mobManager
	) {
		_log.Debug("Loading Turtle data...");

		if (!File.Exists(dataFilePath)) {
			throw new Exception($"Can't find {dataFilePath}");
		}

		var data = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, PrimeJsonMapData>>>(
			File.ReadAllText(dataFilePath)
		);
		if (data is null) {
			throw new Exception("Failed to read Prime data ;-;");
		}

		return data
			.SelectMany(patchData => ParsePatchData(territoryManager, mobManager, patchData))
			.WithValue(patchData => patchData
				.Unzip((ts, us) => (
						ts.SelectMany(dict => dict.AsPairs()).AsDict(),
						us.SelectMany(dict => dict.AsPairs()).AsDict()
					)
				)
			)
			.ForEachError(error => { _log.Error(error); })
			.Value;
	}

	private AccumulatedResults<(TerritorySpawnsDict territories, IDictionary<uint, uint> mobIndexes), string>
		ParsePatchData(
			ITerritoryManager territoryManager,
			IMobManager mobManager,
			KeyValuePair<string, Dictionary<string, PrimeJsonMapData>> patchData
		) {
		if (!Enum.TryParse(patchData.Key.Upper(), out Patch _)) {
			throw new Exception($"Unknown patch: {patchData.Key}");
		}

		var territoryData = patchData
			.Value
			.SelectEntries((territoryName, mapData) => {
					return territoryManager
						.FindTerritoryId(territoryName)
						.ToResult<uint, string>($"No territoryId found for territoryName: {territoryName}")
						.Map(territoryId => {
								var pointData = mapData
									.Points
									.Select(point => point.ToSpawnPoint())
									.AsList();
								return (territoryId, pointData);
							}
						);
				}
			)
			.SelectResults()
			.WithValue(territories => territories.AsDict());

		var mobIndexData = patchData
			.Value
			.SelectEntries((_, mapData) => mapData
				.Marks
				.Select((markName, i) => mobManager
					.FindMobId(markName)
					.ToResult<uint, string>($"No mobId found for mobName: {markName}")
					.Map(mobId => (mobId, (uint)i))
				)
				.SelectResults()
			)
			.SelectMany(x => x)
			.WithValue(mobIxs => mobIxs.Flatten().AsDict());

		return territoryData.PairWith(mobIndexData);
	}
}
