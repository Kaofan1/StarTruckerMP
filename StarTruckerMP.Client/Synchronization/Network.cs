using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using StarTruckerMP.Client.Components;
using StarTruckerMP.Client.Crypto;
using StarTruckerMP.Shared;
using StarTruckerMP.Shared.Cmd;
using StarTruckerMP.Shared.Dto;

namespace StarTruckerMP.Client.Synchronization;

public class Network
{
    public static event Action<int> OnConnected;
    public static event Action OnDisconnected;
    public static event Action<UpdatePositionDto> OnPlayerPositionUpdate;
    public static event Action<UpdateLiveryDto> OnTruckLiveryUpdate;
    public static event Action<UpdateSectorDto> OnPlayerSectorUpdate;
    public static event Action<int, string> OnPlayerNameUpdate;
    public static event Action<int> OnPlayerDisconnected;
    public static event Action<UpdateTrailerDto> OnTrailerUpdate;
    public static event Action<VoiceDto> OnVoiceReceived;

    private static bool _isInitialized;
    private static bool _reportedOfflineLoad;

    /// <summary>
    /// Set only when the player presses Connect in the server browser. Loading a save without that
    /// choice has to stay a single-player session, even when a server address is configured.
    /// </summary>
    private static volatile bool _connectRequested;

    private static NetManager _client;
    private static NetPeer _server;
    private static bool _handshakeCompleted = false;
    private static int _netId = -1;

    // Ids of the other players the server reported since this connection started. The protocol
    // already sends every connected player, so this is the exact online count the F2 panel shows.
    private static readonly HashSet<int> _peers = new();

    // ── Encryption ────────────────────────────────────────────────────────────
    /// <summary>Ephemeral ECDH key pair generated before connecting. Disposed after session key derivation.</summary>
    private static ECDiffieHellman? _ephemeralKey;
    /// <summary>ChaCha20-Poly1305 session cipher, ready after <see cref="HandleWelcome"/>.</summary>
    private static SessionCipher? _sessionCipher;

    public static int NetId => _netId;

    /// <summary>
    /// True between the protocol welcome and the peer disconnect. The live peer state is part of
    /// the answer: a session the game left without closing the socket would otherwise keep
    /// reporting a connection that no longer exists.
    /// </summary>
    public static bool IsConnected =>
        _handshakeCompleted &&
        _client is { IsRunning: true } &&
        _server is not null &&
        (_server.ConnectionState & ConnectionState.Connected) == ConnectionState.Connected;

    /// <summary>Players online, this one included, as the server reported them.</summary>
    public static int PlayerCount => _handshakeCompleted ? _peers.Count + 1 : 0;

    /// <summary>True once the player explicitly picked a server in this game launch.</summary>
    public static bool IsConnectRequested => _connectRequested;

    /// <summary>
    /// Arms the connection for the next loaded sector. The server browser only stores the address,
    /// so this is the one signal that the player actually wants to play online.
    /// </summary>
    public static void RequestConnect() => _connectRequested = true;

    /// <summary>
    /// Ends the session state. Going back to the main menu does not close the UDP connection by
    /// itself, so the next save would still see the old handshake and F2 would open the panel in a
    /// singleplayer game. The disconnect asked for here clears the state through the normal
    /// listener, which is also what stops the polling thread.
    /// </summary>
    public static void ResetSession(string reason)
    {
        App.Log.LogInfo("[Network] Ending the session: " + reason);

        _connectRequested = false;
        _isInitialized = false;
        _reportedOfflineLoad = false;

        if (_server is null)
        {
            ClearSessionState();
            return;
        }

        try
        {
            _server.Disconnect();
        }
        catch (Exception exception)
        {
            App.Log.LogWarning("[Network] Could not close the server connection: " + exception.Message);
            ClearSessionState();
        }
    }

    /// <summary>
    /// Clears the local view of the session without touching the polling thread, which stops on
    /// its own once the peer reports the disconnect.
    /// </summary>
    private static void ClearSessionState()
    {
        _handshakeCompleted = false;
        _netId = -1;
        _peers.Clear();
        _sessionCipher?.Dispose();
        _sessionCipher = null;
        OnDisconnected?.Invoke();
    }
    
    /// <summary>
    /// This should only run once, on plugin startup.
    /// </summary>
    /// <returns></returns>
    public static void SetupConnection()
    {
        GameEventsComponent.ArrivedAtSector += _ =>
        {
            if (!_connectRequested)
            {
                // Loading a save on its own must not connect anywhere: a configured address is a
                // suggestion until the player presses Connect in the server browser.
                if (!_reportedOfflineLoad)
                {
                    _reportedOfflineLoad = true;
                    App.Log.LogInfo("[Network] A save was loaded without picking a server, staying offline.");
                }

                return;
            }

            if (_isInitialized) return;
            
            // Loaded into the map, start server connection
            _isInitialized = true;

            Plugin.StartAttachedThread(Polling);
        };
    }

    public static void SendServerMessage<T>(T data, PacketType packetType)
    {
        try
        {
            var deliveryMethod = packetType switch
            {
                PacketType.UpdatePosition => DeliveryMethod.Unreliable,
                PacketType.ProtocolHello  => DeliveryMethod.ReliableOrdered,
                _                         => DeliveryMethod.ReliableSequenced
            };

            // ProtocolHello is sent before the cipher exists - always plaintext.
            if (packetType == PacketType.ProtocolHello || _sessionCipher is null)
            {
                _server.Send(data.Serialize(packetType), deliveryMethod);
            }
            else
            {
                _server.Send(BuildEncryptedPacket(data.Serialize(packetType)), deliveryMethod);
            }

            if (packetType != PacketType.UpdatePosition)
                App.Log.LogInfo($"Packet:{packetType} out {data.Serialize(packetType).Length} bytes");
        }
        catch (Exception e)
        {
            App.Log.LogError("Failed to send message to server:");
            App.Log.LogError(e);
        }
    }

    /// <summary>Do not use this for normal messages.</summary>
    public static void SendOpusFrame(byte[] opusFrame)
    {
        if (_sessionCipher is null)
        {
            // Cipher not ready yet - drop the frame; it will be missed but that's acceptable.
            return;
        }

        // Build plaintext: [1-byte PacketType][opus bytes]
        var plain = new byte[1 + opusFrame.Length];
        plain[0] = (byte)PacketType.Voice;
        opusFrame.CopyTo(plain, 1);

        _server.Send(BuildEncryptedPacket(plain), DeliveryMethod.Unreliable);
    }

    /// <summary>
    /// Wraps <paramref name="serializedPacket"/> (which already contains the 1-byte PacketType header)
    /// in an EncryptedPayload frame using the current session cipher.
    /// </summary>
    private static byte[] BuildEncryptedPacket(byte[] serializedPacket)
    {
        var encrypted = _sessionCipher!.Encrypt(serializedPacket);
        var frame = new byte[1 + encrypted.Length];
        frame[0] = (byte)PacketType.EncryptedPayload;
        encrypted.CopyTo(frame, 1);
        return frame;
    }

    private static void Polling()
    {
        // Setup connection
        try
        {
            if (!IPEndPoint.TryParse($"{App.ServerAddress.Value}:{App.ServerPort.Value}", out var endPoint))
            {
                App.Log.LogError($"Invalid endpoint {App.ServerAddress.Value}:{App.ServerPort.Value}");
                return;
            }

            var listener = new EventBasedNetListener();
            _client  = new NetManager(listener);

            listener.PeerConnectedEvent += ListenerOnPeerConnectedEvent;
            listener.PeerDisconnectedEvent += ListenerOnPeerDisconnectedEvent;
            listener.NetworkErrorEvent += ListenerOnNetworkErrorEvent;
            listener.NetworkReceiveEvent += ListenerOnNetworkReceiveEvent;
            
            _client.Start();

            // Generate ephemeral ECDH key pair before connecting.
            _ephemeralKey?.Dispose();
            _ephemeralKey = ClientKeyExchange.GenerateEphemeralKeyPair();

            var data = new ProtocolAuthenticateCmd
            {
                Token = PlayerState.Token
            };
            
            _server = _client.Connect(endPoint, data.Serialize(PacketType.ProtocolAuthenticate));
        }
        catch (Exception e)
        {
            App.Log.LogError("Failed to connect to server:");
            App.Log.LogError(e);
            return;
        }
        
        while (!_handshakeCompleted)
        {
            if (Plugin.IsShuttingDown) return;
            _client.PollEvents();
            Thread.Sleep(50);
        }

        while ((_server.ConnectionState & ConnectionState.Connected) == ConnectionState.Connected)
        {
            if (Plugin.IsShuttingDown) return;
            _client.PollEvents();
            Thread.Sleep(50);
        }

        // The game is closing, so a dropped connection is expected and must not be logged: the log
        // calls back into il2cpp after the runtime has already started tearing itself down.
        if (Plugin.IsShuttingDown) return;

        App.Log.LogError("Server Polling end. Connection state: " + _server.ConnectionState);
    }

    private static void ListenerOnNetworkReceiveEvent(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod deliveryMethod)
    {
        try
        {
            var firstByte = reader.GetByte();
            var packetType = (PacketType)firstByte;

            byte[] raw;

            if (packetType == PacketType.EncryptedPayload)
            {
                if (_sessionCipher is null)
                {
                    App.Log.LogError("Received EncryptedPayload but session cipher is not ready - dropping.");
                    return;
                }

                var encFrame = reader.GetRemainingBytes();
                try
                {
                    var plaintext = _sessionCipher.Decrypt(encFrame);
                    if (plaintext.Length < 1) return;
                    packetType = (PacketType)plaintext[0];
                    raw = plaintext[1..];
                }
                catch (CryptographicException ex)
                {
                    App.Log.LogError("Decryption failed: " + ex.Message);
                    return;
                }
            }
            else
            {
                raw = reader.GetRemainingBytes();
            }

            if (packetType is not PacketType.ProtocolWelcome and not PacketType.ProtocolMismatch &&
                !_handshakeCompleted)
                return;

            if (packetType is not PacketType.UpdatePosition and not PacketType.Voice)
                App.Log.LogInfo($"Packet:{packetType} in {raw.Length} bytes");
            
            switch (packetType)
            {
                // ordered by most common to less common
                case PacketType.UpdatePosition:
                    HandlePositionUpdate(raw.Deserialize<UpdatePositionDto>());
                    break;
                case PacketType.Voice:
                    HandleVoice(raw);
                    break;
                case PacketType.UpdateTrailer:
                    HandleTrailerUpdate(raw.Deserialize<UpdateTrailerDto>());
                    break;
                case PacketType.UpdateLivery:
                    HandleUpdateLivery(raw.Deserialize<UpdateLiveryDto>());
                    break;
                case PacketType.UpdateSector:
                    HandleSectorUpdate(raw.Deserialize<UpdateSectorDto>());
                    break;
                case PacketType.SyncPlayers:
                    HandleSyncPlayers(raw.Deserialize<SyncPlayersDto>());
                    break;
                case PacketType.PlayerConnected:
                    HandlePlayerConnected(raw.Deserialize<PlayerSnapshotDto>());
                    break;
                case PacketType.PlayerDisconnected:
                    HandlePlayerDisconnected(raw.Deserialize<PlayerDisconnectedDto>());
                    break;
                case PacketType.ProtocolWelcome:
                    HandleWelcome(raw.Deserialize<ProtocolWelcomeDto>());
                    break;
                case PacketType.ProtocolMismatch:
                    HandleMismatch(raw.Deserialize<ProtocolMismatchDto>());
                    break;
                default:
                    App.Log.LogError($"Received not handled packet type {packetType}");
                    break;
            }
        }
        catch (Exception ex)
        {
            App.Log.LogError("Error handling network message:");
            App.Log.LogError(ex);
        }
        finally
        {
            reader.Recycle();
        }
    }

    private static void HandleVoice(byte[] raw)
    {
        var dto = raw.Deserialize<VoiceDto>();
        OnVoiceReceived?.Invoke(dto);
    }

    private static void HandlePlayerDisconnected(PlayerDisconnectedDto disconnected)
    {
        _peers.Remove(disconnected.NetId);
        OnPlayerDisconnected?.Invoke(disconnected.NetId);
    }

    private static void HandlePlayerConnected(PlayerSnapshotDto snapshot)
    {
        if (snapshot.NetId == _netId)
        {
            App.Log.LogInfo("Received own player snapshot, ignoring.");
            return;
        }

        _peers.Add(snapshot.NetId);

        // The name is raised before the sector update that creates the remote player, so the label
        // exists with the right text from its first frame.
        if (!string.IsNullOrWhiteSpace(snapshot.Name))
            OnPlayerNameUpdate?.Invoke(snapshot.NetId, snapshot.Name);

        OnPlayerSectorUpdate?.Invoke(new UpdateSectorDto
        {
            NetId = snapshot.NetId,
            Sector = snapshot.Sector
        });
        
        OnPlayerPositionUpdate?.Invoke(new UpdatePositionDto
        {
            NetId = snapshot.NetId,
            Position = snapshot.Player.Position,
            Rotation = snapshot.Player.Rotation,
            Velocity = snapshot.Player.Velocity,
            AngVel = snapshot.Player.AngVel,
            IsTruck = false,
            InSeat = false
        });
        
        OnTruckLiveryUpdate?.Invoke(new UpdateLiveryDto
        {
            NetId = snapshot.NetId,
            Livery = snapshot.Livery,
        });
        
        OnTrailerUpdate?.Invoke(new UpdateTrailerDto
        {
            NetId = snapshot.NetId,
            TrailerCount = snapshot.TrailersCount,
            LiveryId = snapshot.TrailerLivery,
            CargoTypeId = snapshot.TrailerCargoTypeId
        });
    }

    private static void HandleSyncPlayers(SyncPlayersDto syncPlayers)
    {
        foreach (var snapshot in syncPlayers.Players) HandlePlayerConnected(snapshot);
    }

    private static void HandleSectorUpdate(UpdateSectorDto sector)
    {
        OnPlayerSectorUpdate?.Invoke(sector);
    }

    private static void HandleUpdateLivery(UpdateLiveryDto livery)
    {
        OnTruckLiveryUpdate?.Invoke(livery);
    }

    private static void HandlePositionUpdate(UpdatePositionDto position)
    {
        OnPlayerPositionUpdate?.Invoke(position);
    }

    private static void HandleMismatch(ProtocolMismatchDto mismatch)
    {
        App.Log.LogError($"Protocol mismatch with server ({mismatch.ServerVersion}). Please update your client (min {mismatch.MinSupportedVersion}).");
        _handshakeCompleted = false;
        _server.Disconnect();
    }

    private static void HandleWelcome(ProtocolWelcomeDto welcome)
    {
        // Derive session key from the server's public key received during HTTPS auth.
        if (_ephemeralKey is not null && PlayerState.ServerPublicKey is { Length: > 0 })
        {
            try
            {
                var sessionKey = ClientKeyExchange.DeriveSessionKey(_ephemeralKey, PlayerState.ServerPublicKey);
                _sessionCipher?.Dispose();
                _sessionCipher = new SessionCipher(sessionKey);
                App.Log.LogInfo("[Crypto] Session cipher established.");
            }
            catch (Exception ex)
            {
                App.Log.LogError("[Crypto] Failed to derive session key: " + ex.Message);
            }
            finally
            {
                _ephemeralKey.Dispose();
                _ephemeralKey = null;
                PlayerState.ServerPublicKey = null;
            }
        }
        else
        {
            App.Log.LogWarning("[Crypto] No ephemeral key or server public key available - UDP traffic will be unencrypted.");
        }

        _handshakeCompleted = true;
        _netId = welcome.NetId;
        RaiseConnected(_netId);
        App.Log.LogInfo("Handshake completed with server. NetId: " + _netId);
    }

    /// <summary>
    /// A plain multicast invoke stops at the first handler that throws, and that used to leave
    /// the handshake half-finished: the sector and livery updates never reached the server.
    /// Each subscriber is isolated so one broken component cannot break the session.
    /// </summary>
    private static void RaiseConnected(int netId)
    {
        var handlers = OnConnected;
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<int>)handler)(netId);
            }
            catch (Exception exception)
            {
                App.Log.LogError("An OnConnected handler failed: " + exception);
            }
        }
    }

    private static void HandleTrailerUpdate(UpdateTrailerDto trailer)
    {
        OnTrailerUpdate?.Invoke(trailer);
    }

    private static void ListenerOnNetworkErrorEvent(IPEndPoint endPoint, SocketError socketError)
    {
        App.Log.LogError($"Network error: {socketError}");
    }

    private static void ListenerOnPeerDisconnectedEvent(NetPeer peer, DisconnectInfo disconnectInfo)
    {
        App.Log.LogInfo($"Disconnected from server {peer.Address}:{peer.Port} ({disconnectInfo.Reason})");
        _handshakeCompleted = false;
        _netId = -1;
        _peers.Clear();

        // The session key belongs to the connection that just ended. Keeping it would encrypt the
        // next session with the old key, so every packet of a reconnect would fail.
        _sessionCipher?.Dispose();
        _sessionCipher = null;

        // A later offline save should report itself again instead of staying silent.
        _reportedOfflineLoad = false;

        OnDisconnected?.Invoke();
    }

    private static void ListenerOnPeerConnectedEvent(NetPeer peer)
    {
        _handshakeCompleted = false;
        _peers.Clear();
        _sessionCipher?.Dispose();
        _sessionCipher = null;

        var hello = new ProtocolHelloCmd
        {
            ProtocolVersion = NetProtocol.CurrentVersion,
            PlayerName = string.IsNullOrWhiteSpace(PlayerState.PlayerName) ? "Player" : PlayerState.PlayerName,
            ClientPublicKey = _ephemeralKey is not null
                ? ClientKeyExchange.ExportPublicKeyBytes(_ephemeralKey)
                : Array.Empty<byte>()
        };
        SendServerMessage(hello, PacketType.ProtocolHello);
        App.Log.LogInfo($"Connected to server {peer.Address}:{peer.Port}, waiting for handshake...");
    }
}