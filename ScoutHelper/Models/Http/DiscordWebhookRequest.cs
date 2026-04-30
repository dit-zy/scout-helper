using Newtonsoft.Json;

namespace ScoutHelper.Models.Http;

public record DiscordWebhookRequest {
	[JsonProperty("username")] public string Username { get; }

	[JsonProperty("avatar_url")] public string AvatarUrl { get; }

	[JsonProperty("content")] public string Content { get; }

	public DiscordWebhookRequest(
		string username,
		string avatarUrl,
		string content
	) {
		Username = username;
		AvatarUrl = avatarUrl;
		Content = content;
	}
}
