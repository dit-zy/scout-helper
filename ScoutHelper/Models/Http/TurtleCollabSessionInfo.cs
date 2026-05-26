using Newtonsoft.Json;

namespace ScoutHelper.Models.Http;

public class TurtleCollabSessionInfo {
	[JsonProperty("readonly_url")] public string ReadonlyUrl { get; init; }
	[JsonProperty("mob_counts")] public TurtleCollabSessionInfoMobCounts MobCounts { get; init; }

	[JsonConstructor]
	public TurtleCollabSessionInfo(string readonlyUrl, TurtleCollabSessionInfoMobCounts mobCounts) {
		ReadonlyUrl = readonlyUrl;
		MobCounts = mobCounts;
	}
}
