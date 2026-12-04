using System.Net;
using System.Text.Json;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using Posnex.BLL.Notifications;
using Posnex.Entities;
using BrowserSubscription = Lib.Net.Http.WebPush.PushSubscription;
using PushSubscription = Posnex.Entities.PushSubscription;

namespace Posnex.Api.Infrastructure;

public enum PushResult
{
    Sent,
    /// <summary>El dispositivo ya no existe: hay que borrar su registro.</summary>
    Expired,
    Failed
}

/// <summary>Envía un aviso a Android (Firebase) o a un navegador (Web Push).</summary>
public sealed class PushSender(
    HttpClient httpClient, IOptions<PushOptions> options, ILogger<PushSender> logger) : IDisposable
{
    /// <summary>Canal de Android que crea la app; si cambia aquí, también cambia en la app.</summary>
    private const string AndroidChannel = "pedidos";
    private const int TimeToLiveSeconds = 60 * 60;

    private readonly Lazy<FirebaseMessaging?> firebase = new(() => options.Value.FirebaseEnabled
        ? FirebaseMessaging.GetMessaging(FirebaseApp.Create(new AppOptions
        {
            Credential = CredentialFactory
                .FromJson<ServiceAccountCredential>(options.Value.FirebaseServiceAccountJson!).ToGoogleCredential()
        }, "posnex"))
        : null);

    private readonly Lazy<PushServiceClient?> browsers = new(() => options.Value.WebPushEnabled
        ? new PushServiceClient(httpClient)
        {
            AutoRetryAfter = false,
            DefaultAuthentication = new VapidAuthentication(options.Value.WebPushPublicKey, options.Value.WebPushPrivateKey)
            {
                Subject = options.Value.PublicWebUrl
            }
        }
        : null);

    public async Task<PushResult> SendAsync(
        PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            return subscription.Channel == PushChannel.Firebase
                ? await SendToAndroidAsync(subscription, notification, cancellationToken)
                : await SendToBrowserAsync(subscription, notification, cancellationToken);
        }
        catch (FirebaseMessagingException exception) when (exception.MessagingErrorCode == MessagingErrorCode.Unregistered)
        {
            return PushResult.Expired;
        }
        catch (PushServiceClientException exception)
            when (exception.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
        {
            return PushResult.Expired;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "No se entregó un aviso por {Channel}.", subscription.Channel);
            return PushResult.Failed;
        }
    }

    public void Dispose() => httpClient.Dispose();

    private async Task<PushResult> SendToAndroidAsync(
        PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
    {
        if (firebase.Value is not { } messaging)
        {
            logger.LogWarning("Aviso omitido: falta configurar Firebase.");
            return PushResult.Failed;
        }
        await messaging.SendAsync(new Message
        {
#pragma warning disable CS0618 // El plugin de Capacitor entrega el token de registro, no el identificador de instalación.
            Token = subscription.Endpoint,
#pragma warning restore CS0618
            Notification = new Notification { Title = notification.Title, Body = notification.Body },
            Data = notification.Data,
            Android = new AndroidConfig
            {
                Priority = Priority.High,
                TimeToLive = TimeSpan.FromSeconds(TimeToLiveSeconds),
                // Sin la hora, la librería manda el año 1 y Android muestra el aviso como muy antiguo.
                Notification = new AndroidNotification { ChannelId = AndroidChannel, EventTimestamp = DateTime.UtcNow }
            }
        }, cancellationToken);
        return PushResult.Sent;
    }

    private async Task<PushResult> SendToBrowserAsync(
        PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
    {
        if (browsers.Value is not { } client)
        {
            logger.LogWarning("Aviso omitido: falta configurar Web Push.");
            return PushResult.Failed;
        }
        var target = new BrowserSubscription { Endpoint = subscription.Endpoint };
        target.SetKey(PushEncryptionKeyName.P256DH, subscription.PublicKey);
        target.SetKey(PushEncryptionKeyName.Auth, subscription.AuthSecret);

        // Forma que entiende el service worker de Angular: muestra el aviso y abre la página indicada.
        var payload = JsonSerializer.Serialize(new
        {
            notification = new
            {
                title = notification.Title,
                body = notification.Body,
                icon = "/assets/app-icon-192.png",
                data = new
                {
                    onActionClick = new Dictionary<string, object>
                    {
                        ["default"] = new { operation = "navigateLastFocusedOrOpen", url = notification.Path }
                    }
                }
            }
        });
        await client.RequestPushMessageDeliveryAsync(target, new PushMessage(payload)
        {
            TimeToLive = TimeToLiveSeconds,
            Urgency = PushMessageUrgency.High
        }, cancellationToken);
        return PushResult.Sent;
    }
}
