using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using Dalamud.Plugin.Services;
using DitzyExtensions;
using Newtonsoft.Json;
using ScoutHelper.Models.Http;

namespace ScoutHelper.Utils;

public static class HttpUtils {
	private static readonly JsonSerializerSettings JsonSerializerSettings = new() {
		DateFormatString = "yyyy'-'MM'-'dd'T'HH':'mm':'ssK",
		DateTimeZoneHandling = DateTimeZoneHandling.Utc,
		NullValueHandling = NullValueHandling.Ignore,
	};

	public static Task<Result<U, HttpError>> DoRequest<U>(
		IPluginLog log,
		Func<Task<HttpResponseMessage>> requestAction
	) =>
		DoRequest<U, U>(log, requestAction, response => response);

	public static Task<Result<R, HttpError>> DoRequest<U, R>(
		IPluginLog log,
		Func<Task<HttpResponseMessage>> requestAction,
		Func<U, R> responseTransform
	) =>
		DoRequest(log, requestAction)
			.Then(
				result => result.Bind<string, R, HttpError>(
					responseJson => Utils.Try(
						() => responseTransform(JsonConvert.DeserializeObject<U>(responseJson)!),
						e => new HttpError(HttpErrorType.Unknown, e)
					)
				)
			);

	public static async Task<Result<string, HttpError>> DoRequest(
		IPluginLog log,
		Func<Task<HttpResponseMessage>> requestAction
	) {
		try {
			var response = await requestAction();
			log.Debug(
				"Request: {0:l}\n\nResponse: {1:l}",
				response.RequestMessage!.ToString(),
				response.ToString()
			);

			response.EnsureSuccessStatusCode();

			var responseJson = await response.Content.ReadAsStringAsync();
			log.Debug("Response body: {0:l}", responseJson);
			return responseJson;
		} catch (TimeoutException e) {
			return new HttpError(HttpErrorType.Timeout, e);
		} catch (OperationCanceledException e) {
			return new HttpError(HttpErrorType.Canceled, e);
		} catch (HttpRequestException e) {
			return new HttpError(HttpErrorType.HttpException, e);
		} catch (Exception e) {
			return new HttpError(HttpErrorType.Unknown, e);
		}
	}

	public static Task<Result<U, HttpError>> DoRequest<T, U>(
		IPluginLog log,
		T requestObject,
		Func<HttpContent, Task<HttpResponseMessage>> requestAction
	) =>
		DoRequest<T, U, U>(log, requestObject, requestAction, response => response);

	public static Task<Result<R, HttpError>> DoRequest<T, U, R>(
		IPluginLog log,
		T requestObject,
		Func<HttpContent, Task<HttpResponseMessage>> requestAction,
		Func<U, R> responseTransform
	) =>
		DoRequest(log, requestObject, requestAction)
			.Then(
				result => result.Bind<string, R, HttpError>(
					responseJson => Utils.Try(
						() => responseTransform(JsonConvert.DeserializeObject<U>(responseJson)!),
						e => new HttpError(HttpErrorType.Unknown, e)
					)
				)
			);

	public static async Task<Result<string, HttpError>> DoRequest<T>(
		IPluginLog log,
		T requestObject,
		Func<HttpContent, Task<HttpResponseMessage>> requestAction
	) {
		try {
			var requestPayload = JsonConvert.SerializeObject(requestObject, JsonSerializerSettings);
			log.Debug("Request body: {0:l}", requestPayload);
			var requestContent = new StringContent(requestPayload, Encoding.UTF8, Constants.MediaTypeJson);

			var response = await requestAction(requestContent);
			log.Debug(
				"Request: {0:l}\n\nResponse: {1:l}",
				response.RequestMessage!.ToString(),
				response.ToString()
			);

			response.EnsureSuccessStatusCode();

			var responseJson = await response.Content.ReadAsStringAsync();
			log.Debug("Response body: {0:l}", responseJson);
			return responseJson;
		} catch (TimeoutException e) {
			return new HttpError(HttpErrorType.Timeout, e);
		} catch (OperationCanceledException e) {
			return new HttpError(HttpErrorType.Canceled, e);
		} catch (HttpRequestException e) {
			return new HttpError(HttpErrorType.HttpException, e);
		} catch (Exception e) {
			return new HttpError(HttpErrorType.Unknown, e);
		}
	}
}
