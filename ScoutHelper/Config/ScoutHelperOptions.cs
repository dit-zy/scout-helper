namespace ScoutHelper.Config;

public record ScoutHelperOptions(
	string BearDataFile,
	string SirenDataFile,
	string TurtleDataFile,
	string PrimeDataFile,
	string DiscordIconFilePrefix
);
