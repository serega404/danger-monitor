using DangerMonitor.Api.Configuration;
using DangerMonitor.Api.Processing;
using Microsoft.Extensions.Options;
using TL;
using WTelegram;

namespace DangerMonitor.Api.Telegram;

public sealed class TelegramIngestionService(
    IServiceScopeFactory scopeFactory,
    IOptions<TelegramOptions> options,
    ILogger<TelegramIngestionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.ApiId == 0 || string.IsNullOrWhiteSpace(options.Value.ApiHash) || options.Value.Channels.Length == 0)
        {
            logger.LogInformation("Telegram ingestion is not configured; listener is disabled");
            return;
        }

        try
        {
            using var client = new Client(Config);
            ApplyProxy(client);
            await client.LoginUserIfNeeded();
            var configuredChannels = await ResolveConfiguredChannelsAsync(client, stoppingToken);
            client.OnUpdates += updates => HandleUpdatesAsync(updates, configuredChannels, stoppingToken);
            logger.LogInformation("Telegram client logged in. Configured channels: {Channels}", string.Join(", ", options.Value.Channels));

            if (options.Value.BackfillOnStartup)
            {
                await BackfillAsync(client, stoppingToken);
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Telegram ingestion failed");
        }
    }

    private string? Config(string what)
    {
        return what switch
        {
            "api_id" => options.Value.ApiId.ToString(),
            "api_hash" => options.Value.ApiHash,
            "phone_number" => options.Value.PhoneNumber,
            "session_pathname" => options.Value.SessionPath,
            "verification_code" => GetSecretOrAsk(options.Value.VerificationCode, "Telegram verification code: "),
            "password" => GetSecretOrAsk(options.Value.TwoFactorPassword, "Telegram 2FA password: "),
            _ => null
        };
    }

    private void ApplyProxy(Client client)
    {
        var proxy = options.Value.Proxy;
        if (!proxy.Enabled)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(proxy.MtProxyUrl))
        {
            client.MTProxyUrl = proxy.MtProxyUrl;
            logger.LogInformation("MTProxy configured via MtProxyUrl");
        }
        else if (!string.IsNullOrWhiteSpace(proxy.Host) && proxy.Port > 0)
        {
            var url = $"https://t.me/proxy?server={proxy.Host}&port={proxy.Port}";
            if (!string.IsNullOrWhiteSpace(proxy.Secret))
            {
                url += $"&secret={proxy.Secret}";
            }
            client.MTProxyUrl = url;
            logger.LogInformation("MTProxy configured via Host:Port: {Host}:{Port}", proxy.Host, proxy.Port);
        }
        else
        {
            logger.LogWarning("Proxy enabled but no valid configuration found (set MtProxyUrl or Host+Port)");
        }
    }

    private static string? Ask(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine();
    }

    private static string? GetSecretOrAsk(string configuredValue, string prompt)
    {
        if (!string.IsNullOrWhiteSpace(configuredValue))
        {
            return configuredValue;
        }

        return Console.IsInputRedirected ? null : Ask(prompt);
    }

    public async Task ProcessMessageAsync(IncomingTelegramMessage message, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<MessageProcessingService>();
        await processor.ProcessAsync(message, cancellationToken);
    }

    private async Task HandleUpdatesAsync(UpdatesBase updates, IReadOnlyDictionary<long, string> configuredChannels, CancellationToken cancellationToken)
    {
        foreach (var update in updates.UpdateList)
        {
            var message = update switch
            {
                UpdateNewChannelMessage channelMessage => channelMessage.message as Message,
                _ => null
            };

            if (message is null || string.IsNullOrWhiteSpace(message.message))
            {
                continue;
            }

            var channel = ResolveConfiguredChannelName(message, configuredChannels);
            if (channel is null)
            {
                continue;
            }

            await ProcessMessageAsync(new IncomingTelegramMessage(
                channel,
                message.ID,
                message.Date,
                message.message,
                BuildMessageUrl(channel, message.ID)), cancellationToken);
        }
    }

    private async Task BackfillAsync(Client client, CancellationToken cancellationToken)
    {
        foreach (var configuredChannel in options.Value.Channels)
        {
            var username = configuredChannel.Trim().TrimStart('@');
            try
            {
                var resolved = await client.Contacts_ResolveUsername(username);
                var peer = resolved?.Chat is Channel channel ? channel : null;
                if (peer is null)
                {
                    logger.LogWarning("Telegram channel {Channel} was not resolved to a channel", configuredChannel);
                    continue;
                }

                var history = await client.Messages_GetHistory(peer, limit: options.Value.BackfillLimit);
                foreach (var message in history.Messages.OfType<Message>().OrderBy(x => x.ID))
                {
                    if (string.IsNullOrWhiteSpace(message.message))
                    {
                        continue;
                    }

                    await ProcessMessageAsync(new IncomingTelegramMessage(
                        username,
                        message.ID,
                        message.Date,
                        message.message,
                        BuildMessageUrl(username, message.ID)), cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Telegram backfill failed for {Channel}", configuredChannel);
            }
        }
    }

    private async Task<IReadOnlyDictionary<long, string>> ResolveConfiguredChannelsAsync(Client client, CancellationToken cancellationToken)
    {
        var resolved = new Dictionary<long, string>();

        foreach (var configuredChannel in options.Value.Channels)
        {
            var username = configuredChannel.Trim().TrimStart('@');
            try
            {
                var chat = await client.Contacts_ResolveUsername(username);
                if (chat?.Chat is Channel channel)
                {
                    resolved[channel.ID] = username;
                }
                else
                {
                    logger.LogWarning("Configured Telegram channel {Channel} was not resolved to a channel", configuredChannel);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to resolve configured Telegram channel {Channel}", configuredChannel);
            }
        }

        return resolved;
    }

    private string? ResolveConfiguredChannelName(Message message, IReadOnlyDictionary<long, string> configuredChannels)
    {
        if (message.Peer is PeerChannel peerChannel)
        {
            return configuredChannels.TryGetValue(peerChannel.channel_id, out var channel)
                ? channel
                : null;
        }

        return null;
    }

    private static string BuildMessageUrl(string channel, int id) => $"https://t.me/{channel.TrimStart('@')}/{id}";
}
