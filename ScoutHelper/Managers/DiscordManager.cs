using System.Threading.Tasks;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using ScoutHelper.Config;
using ScoutHelper.Models.Http;
using ScoutHelper.Utils;

namespace ScoutHelper.Managers;

public class DiscordManager {
	private readonly IPluginLog _log;
	private readonly Configuration _conf;
	private readonly IPlayerState _playerState;
	private readonly ITextureProvider _textureProvider;
	private readonly HttpClientGenerator _httpClientGenerator;

	private readonly string _iconFgFile;
	private readonly string _iconBgFile;

	public IDalamudTextureWrap IconFg => _textureProvider.GetFromFile(_iconFgFile).GetWrapOrEmpty();
	public IDalamudTextureWrap IconBg => _textureProvider.GetFromFile(_iconBgFile).GetWrapOrEmpty();

	public DiscordManager(
		IPluginLog log,
		Configuration conf,
		IPlayerState playerState,
		ITextureProvider textureProvider,
		ScoutHelperOptions options
	) {
		_log = log;
		_conf = conf;
		_playerState = playerState;
		_textureProvider = textureProvider;

		_iconFgFile = options.DiscordIconFilePrefix + ".png";
		_iconBgFile = options.DiscordIconFilePrefix + "-bg.png";

		_httpClientGenerator = new HttpClientGenerator(
			_log,
			() => _conf.TurtleApiBaseUrl,
			client => client.Timeout = _conf.TurtleApiTimeout
		);
	}

	public string GetPostText(string text) {
		var charName = _playerState.CharacterName;
		var homeWorld = _playerState.HomeWorld.ValueNullable?.Name.ToString() ?? "Unknown World";
		return $"{text} (scout: [{homeWorld}] {charName})";
	}

	public async Task PostToDiscord(string text) {
		await
			HttpUtils.DoRequest(
				_log,
				new DiscordWebhookRequest(
					Constants.DiscordUsername,
					Constants.DiscordAvatarUrl,
					GetPostText(text)
				),
				content => _httpClientGenerator.Client.PostAsync(
					_conf.DiscordWebhook,
					content
				)
			).HandleHttpError(
				_log,
				"timed out while trying to post to discord.",
				"operation canceled while trying to post to discord.",
				"http exception while trying to post to discord.",
				"unknown exception while trying to post to discord."
			);
	}
}
