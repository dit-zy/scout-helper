using System;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using DitzyExtensions;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using ScoutHelper.Config;

namespace ScoutHelper.Managers;

public partial class MetricsManager : IDisposable {
	private readonly IPluginLog _log;
	private readonly Configuration _conf;

	private readonly SemaphoreSlim _loggingLock = new(1, 1);

	private ILoggerFactory? _loggerFactory = null;
	private MetricsLogger? _logger = null;
	private string _activeLogger = string.Empty;
	private volatile bool _stopAllOperations = false;

	private string OtlpEndpoint => _conf.OtlpEndpoind;
	private string OtlpAuth => _conf.OtlpAuth.IsNotBlank() ? _conf.OtlpAuth : $"Basic {Constants.OtlpDefaultKey}";
	private string OtlpEndpointDesc => OtlpEndpoint + OtlpAuth;

	public MetricsManager(IPluginLog log, Configuration conf) {
		_log = log;
		_conf = conf;
	}

	public void Dispose() {
		if (Interlocked.Exchange(ref _stopAllOperations, true)) return;

		_ = Task.Run(async () => {
				await LockAsync();

				RazeLogger();
				// _loggingLock is deliberately not disposed, to avoid undefined behavior
				// with others waiting for the lock. "undefined" could include a deadlock,
				// which is unacceptable. SemaphoreSlim doesn't actually need to be disposed.
			}
		);
	}

	private async Task<bool> LockAsync() {
		try {
			await _loggingLock.WaitAsync();
		} catch (Exception) {
			return false;
		}
		return true;
	}

	private void Unlock() {
		_loggingLock.Release();
	}

	private bool EnsureLogger() {
		if (_stopAllOperations) return false;

		if (!_conf.OtlpCollectMetrics) {
			RazeLogger();
			return false;
		}

		if (_activeLogger == OtlpEndpointDesc) return true;

		RazeLogger();
		_logger = BuildLogger();

		return _logger != null;
	}

	private void RazeLogger() {
		_loggerFactory?.Dispose();
		_loggerFactory = null;
		_logger = null;
		_activeLogger = string.Empty;
	}

	private MetricsLogger? BuildLogger() {
		try {
			_log.Debug($"building metrics logger on endpoint: {OtlpEndpoint}");

			_loggerFactory = LoggerFactory.Create(builder => builder
				.AddOpenTelemetry(options => {
						options.SetResourceBuilder(
							ResourceBuilder.CreateEmpty().AddService("scouthelper", autoGenerateServiceInstanceId: false)
						);
						options.AddOtlpExporter(o => {
								o.Endpoint = new Uri(OtlpEndpoint);
								o.Protocol = OtlpExportProtocol.HttpProtobuf;
								o.Headers = $"Authorization={OtlpAuth}";
							}
						);
					}
				)
			);

			var logger = _loggerFactory.CreateLogger<MetricsManager>();

			_activeLogger = OtlpEndpointDesc;

			return new MetricsLogger(logger);
		} catch (Exception) {
			_log.Warning("exception occurred while building the metric logger. skipping metric.");
		}
		return null;
	}

	public void IncrementTrackerUsage(string tracker, bool isFullText, bool postToDiscord) =>
		EffectMetric(() => _logger!.LogTrackerGeneration(tracker, isFullText ? "full_text" : "link", postToDiscord));

	public void IncrementTurtleCollab(string mode) =>
		EffectMetric(() => _logger!.LogTurtleCollab(mode));

	public void IncrementDiscordPost(Configuration conf) =>
		EffectMetric(() => _logger!.LogPostToDiscord(conf.DiscordSkipConfirmation));

	private void EffectMetric(Action metricAction) {
		_ = Task.Run(async () => {
				if (_stopAllOperations) return;
				if (!await LockAsync()) return;

				try {
					if (_stopAllOperations) return;
					if (!EnsureLogger()) return;
					_log.Debug("logging metric...");
					metricAction();
				} catch (Exception) {
					_log.Warning("exception occurred while attempting to publish a metric. attempt skipped.");
				} finally {
					Unlock();
				}
			}
		);
	}

	private partial class MetricsLogger {
		private readonly ILogger _logger;

		public MetricsLogger(ILogger logger) {
			_logger = logger;
		}

		[LoggerMessage(
			Level = LogLevel.Information,
			Message = "attempted tracker generation {Tracker} {CopyMode} {UsedDiscordAltClick}"
		)]
		public partial void LogTrackerGeneration(
			string tracker,
			string copyMode,
			bool usedDiscordAltClick
		);

		[LoggerMessage(
			Level = LogLevel.Information,
			Message = "attempted turtle collab {CollabMode}"
		)]
		public partial void LogTurtleCollab(
			string collabMode
		);

		[LoggerMessage(
			Level = LogLevel.Information,
			Message = "posted to discord {SkippedConfirmation}"
		)]
		public partial void LogPostToDiscord(
			bool skippedConfirmation
		);
	}
}
