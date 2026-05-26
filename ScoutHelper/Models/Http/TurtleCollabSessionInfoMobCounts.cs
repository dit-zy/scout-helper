using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ScoutHelper.Models.Http;

public class TurtleCollabSessionInfoMobCounts {
	// [JsonProperty("total_mobs")]
	public uint TotalMobs { get; init; }

	// commented out because otherwise the deserializer tries to do the dictionary
	// conversion, which fails when there are no mobs in the tracker.
	// [JsonProperty("by_expansion")]
	public IDictionary<string, uint> MobsByExpansion { get; init; }

	[JsonConstructor]
	public TurtleCollabSessionInfoMobCounts(uint totalMobs, JToken byExpansion) {
		TotalMobs = totalMobs;
		// when there are no mobs in the tracker, `byExpansion` is an empty array,
		// which would cause the object conversion to error. so we need this check.
		if (byExpansion is not JObject)
			MobsByExpansion = new Dictionary<string, uint>();
		else
			MobsByExpansion = byExpansion.ToObject<Dictionary<string, uint>>()!;
	}
}
