using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;
using Il2CppInterop.Runtime.Attributes;
using StarTruckerMP.Client.Patches;
using StarTruckerMP.Client.Synchronization;
using StarTruckerMP.Client.UI;
using StarTruckerMP.Shared;
using StarTruckerMP.Shared.Cmd;
using UnityEngine;
using UnityEngine.SceneManagement;
using Quaternion = UnityEngine.Quaternion;
using Vector3 = UnityEngine.Vector3;

namespace StarTruckerMP.Client.Components;

public class GameEventsComponent : MonoBehaviour
{
    public static event Action<string> ArrivedAtSector;
    
    private void Awake()
    {
        App.Log.LogInfo("GameEventsComponent Awake");
        DontDestroyOnLoad(gameObject);
        OverlayManager.MessageReceived += (type, data) =>
        {
            switch (type)
            {
                case "inspectObjectExtra":
                    App.Log.LogInfo($"[Object Inspector] request extra data for object {data}");
                    GetMoreData(data);
                    break;
            }
        };

        Network.OnConnected += netId => Connected();
        Network.OnDisconnected += () =>
        {
            // A dropped session takes the panel with it, so a save that is now played alone
            // does not keep a stale multiplayer board on screen.
            HudPanel.Hide();
            HudPanel.PushState();
        };
    }

    private bool _loaded;

    /// <summary>
    /// Work that has to touch the game's objects waits here and runs from Update: overlay
    /// messages arrive on the pipe thread, and a Unity object may only be used on the main thread.
    /// </summary>
    private static readonly List<(float Delay, Action Action)> MainThreadQueue = new();

    [HideFromIl2Cpp]
    public static void RunOnMainThread(Action action, float delaySeconds = 0f)
    {
        if (action == null)
            return;

        lock (MainThreadQueue)
            MainThreadQueue.Add((Math.Max(0f, delaySeconds), action));
    }

    [HideFromIl2Cpp]
    private static void DrainMainThreadQueue()
    {
        var delta = Time.unscaledDeltaTime;
        var ready = new List<Action>();

        lock (MainThreadQueue)
        {
            for (var index = MainThreadQueue.Count - 1; index >= 0; index--)
            {
                var (delay, action) = MainThreadQueue[index];
                delay -= delta;
                if (delay > 0f)
                {
                    MainThreadQueue[index] = (delay, action);
                    continue;
                }

                MainThreadQueue.RemoveAt(index);
                ready.Add(action);
            }
        }

        // The loop above walks backwards, so reverse the batch to keep the queue in order.
        ready.Reverse();

        foreach (var action in ready)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                App.Log.LogError("[MainThread] Queued action failed: " + exception);
            }
        }
    }

    /// <summary>Set once when the HUD cannot be reached, so Update stops calling into it.</summary>
    private bool _hudUnavailable;
    
    private GameObject _player;
    private GameObject _playerCam;
    private Rigidbody _playerRigid;
    private PlayerLocation _playerLocation;

    private GameObject _truck;
    private Rigidbody _truckRigid;
    private StarTruck _starTruck;
    
    private void OnArrivedAtSector(Il2CppSystem.Object sender, Il2CppSystem.EventArgs args)
    {
        PlayerState.Sector = GameObject.Find("[Sector]").scene.name;
        App.Log.LogInfo($"[GameEvents] Arrived at sector '{PlayerState.Sector}'.");
        ArrivedAtSector?.Invoke(PlayerState.Sector);
        
        // This event also happens when the player loads a saved game, so the references are kept
        // while they are alive. Going back to the main menu destroys those objects, and the next
        // load has to resolve them again instead of reusing dead il2cpp pointers.
        if (_loaded && _player != null && _truck != null) return;
        _loaded = true;

        _player = GameObject.FindGameObjectWithTag("Player");
        PlayerState.Player = _player;
        _playerCam = GameObject.FindGameObjectWithTag("MainCamera");
        _playerRigid = _player?.GetComponent<Rigidbody>();
        _playerLocation = _player?.GetComponent<PlayerLocation>();
        
        _truck = GameObject.Find("StarTruck(Clone)"); // clone?
        if (_truck == null)
        {
            App.Log.LogWarning("[GameEvents] No truck in this scene yet, waiting for the next arrival.");
            _loaded = false;
            return;
        }

        if (_truck.GetComponent<CbRadioPttComponent>() == null)
            _truck.AddComponent<CbRadioPttComponent>();

        PlayerState.Truck = _truck;
        _truckRigid = _truck?.GetComponent<Rigidbody>();
        var truckInterior = _truck?.transform.Find("Interior");
        var root = truckInterior?.Find("SpaceSuit_Root");
        var suit = root?.Find("SpaceSuit");
        if (suit && suit.childCount > 0) 
            PlayerState.SpaceSuit = suit.GetChild(0).gameObject;

        _starTruck = _truck.GetComponentInChildren<StarTruck>();
        var connector = _starTruck?.maglockConnector;
        if (connector != null)
        {
            connector.hitchControl.onTriggered += new System.Action<Il2CppSystem.Object, Il2CppSystem.EventArgs>((s, e) =>
            {
                var current = _starTruck?.maglockConnector;
                if (current == null) return;

                if (current.hitchedCargo)
                    OnHitchCargo(current.hitchedCargo);
                else
                    OnUnhitchCargo();
            });
        }
        else
        {
            App.Log.LogWarning("[GameEvents] The truck has no maglock connector, cargo updates are disabled until the next arrival.");
        }

        if (!_pptRunning) PlayerPositionThread();
        if (!_tptRunning) TruckPositionThread();
    }

    private float _nextFontFallbackCheck;

    private void Connected()
    {
        // The F2 panel follows a connect or a drop.
        HudPanel.PushState();

        // The handshake can finish before the truck exists (or with a connector that has no
        // cargo attached yet), so every step is optional here.
        var connector = _starTruck?.maglockConnector;
        if (connector is null || !connector.hitched)
            return;

        var cargo = connector.hitchedCargo;
        if (cargo is null)
            return;

        OnHitchCargo(cargo);
    }

    private void OnUnhitchCargo()
    {
        App.Log.LogInfo("Unhitched cargo");
        // we unhitched a cargo, we need to notify the server
        Network.SendServerMessage(new UpdateTrailerCmd()
        {
            TrailerCount = 0,
            LiveryId = null
        }, PacketType.UpdateTrailer);
    }

    private void OnHitchCargo(CargoContainer cargo)
    {
        if (cargo is null)
        {
            App.Log.LogWarning("Hitched cargo event without a cargo container, skipping.");
            return;
        }

        // A cargo that is still being initialised has no damage applier or record yet. Throwing
        // here used to abort the whole OnConnected list, which also killed the sector and livery
        // updates the server needs, so nothing is allowed to escape this method.
        try
        {
            App.Log.LogInfo("Hitched cargo");

            var trailersCount = _starTruck?.HitchedTrailersCount ?? 0;
            var damageApplier = cargo.damageApplier;
            var livery = damageApplier is null
                ? null
                : damageApplier.CurrentLiveryId ?? damageApplier.AppliedLiveryId;

            if (string.IsNullOrEmpty(livery))
                App.Log.LogError("Couldn't retrieve livery for hitched cargo, sending null");

            var cargoType = cargo.cargoRecord?.cargoType;
            string cargoTypeId = null;

            var catalogue = CargoMetadataProvider.instance?.cargoCatalogue;
            if (cargoType is not null && catalogue is not null)
            {
                foreach (var kvp in catalogue.lookUp)
                {
                    if (kvp.value._displayNameId == cargoType._displayNameId)
                    {
                        cargoTypeId = kvp.key;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(cargoTypeId))
                App.Log.LogError("Couldn't retrieve cargoTypeId for hitched cargo, sending null");

            App.Log.LogInfo($"Cargo data: {trailersCount}, {livery}, {cargoTypeId}");

            Network.SendServerMessage(new UpdateTrailerCmd()
            {
                TrailerCount = trailersCount,
                LiveryId = livery,
                CargoTypeId = cargoTypeId
            }, PacketType.UpdateTrailer);
        }
        catch (Exception exception)
        {
            App.Log.LogError("Could not report the hitched cargo: " + exception.Message);
        }
    }

    private bool _subscribedToSectorArrival = false;

    private bool _inMainMenu;
    private float _mainMenuSince;
    
    private void Update()
    {
        DrainMainThreadQueue();

        // Unity objects may only be read on the main thread, so the position threads get a copy
        // of the pose instead of touching the game objects themselves.
        CapturePoses();
        CheckSceneBoundObjects();
        CheckMainMenuSession();

        if (SectorPersistence.instance && !_subscribedToSectorArrival)
        {
            SectorPersistence.instance.onArrivedAtSector.onTriggered +=
                new System.Action<Il2CppSystem.Object, Il2CppSystem.EventArgs>(OnArrivedAtSector);
            _subscribedToSectorArrival = true;
        }
        
        // TODO: maybe this component not exists?
        if (PlayerState.SpaceSuitMats == null &&  PlayerState.SpaceSuit != null)
            PlayerState.SpaceSuitMats = PlayerState.SpaceSuit.GetComponent<MeshRenderer>()?.materials.ToArray();
        
        // Real overlay hotkeys: F2 toggles the status panel and F9 opens the server browser.
        // Font assets are loaded by the game after the plugin starts, so the fallback is added
        // once they appear instead of only at start up.
        if (!Patches.FontFallback.Installed && Time.unscaledTime >= _nextFontFallbackCheck)
        {
            _nextFontFallbackCheck = Time.unscaledTime + 3f;
            Patches.FontFallback.TryInstall();
        }

        // F9 is the fallback for the main menu button: it opens the multiplayer server list
        // even when a game update changes the menu and the button cannot be added.
        if (Input.GetKeyDown(KeyCode.F9))
        {
            App.Log.LogInfo("[Multiplayer] F9 => open server list");
            MultiplayerPanel.Open();
        }

        // F2 toggles the small panel with the connection, the online players and this player's id.
        // It stays click-through, so the game keeps the mouse and the keyboard. A failure is
        // reported once instead of every frame, because this runs in Update.
        if (!_hudUnavailable)
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.F2))
                {
                    // The panel is a multiplayer status board. A save loaded outside the
                    // Multiplayer flow has no session, so F2 does nothing there instead of
                    // covering the game with a panel that only says "disconnected".
                    if (Network.IsConnected && !_inMainMenu)
                    {
                        App.Log.LogInfo("[Hud] F2 => toggle panel");
                        HudPanel.Toggle();
                    }
                    else
                    {
                        App.Log.LogInfo("[Hud] F2 ignored: no multiplayer session.");
                        HudPanel.Hide();
                    }
                }

                if (HudPanel.IsVisible)
                    HudPanel.Tick();
            }
            catch (Exception exception)
            {
                _hudUnavailable = true;
                App.Log.LogError("[Hud] The panel is unavailable for this session: " + exception);
            }
        }

        if (Input.GetKeyDown(KeyCode.F3))
        {
            // Raycast
            if (Camera.main)
            {
                var ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit))
                {
                    App.Log.LogInfo("[Object Inspector] object hit!");
                    // we hit something
                    var objectData = new ObjectData();
                    
                    var go = hit.transform.gameObject;
                    objectData.Name = go.name;
                    objectData.Type = $"{go.GetType().FullName}";
                    objectData.Go = go;
                    AddChildComponents(objectData, go);
                    
                    OverlayManager.PostMessage("inspectObject", objectData);

                    _inspectedObject = objectData;

                    void AddChildComponents(ObjectData data, GameObject obj, int depth = 0)
                    {
                        if (depth > 3) return;

                        // components of this obj
                        foreach (var component in obj.GetComponents<Component>())
                        {
                            var compData = new ObjectData()
                            {
                                Name = component.name,
                                Type = component.GetIl2CppType().FullName,
                                Go = component.gameObject
                            };
                            data.Children.Add(compData);
                        }

                        // childs of this obj
                        for (int i = 0; i < obj.transform.childCount; i++)
                        {
                            var child = obj.transform.GetChild(i).gameObject;
                            var childData = new ObjectData()
                            {
                                Name = child.name,
                                Type = child.GetIl2CppType().FullName,
                                Go = child
                            };
                            AddChildComponents(childData, child, depth + 1);
                            data.Children.Add(childData);
                        }
                    }
                }
            }
        }

        if (Input.GetKeyDown(KeyCode.F8))
        {
            App.Log.LogInfo("[Overlay] running diagnostics page");
            OverlayManager.RunDiagnostics();
        }
    }

    private class ObjectData
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = "n/a";
        public string Type { get; set; } = "unk";
        public List<ObjectData> Children { get; set; } = [];
        
        [NotMapped]
        [JsonIgnore]
        internal GameObject Go { get; set; } 
    }

    private class ObjectExtraData
    {
        public string K { get; set; }
        public string V { get; set; }
    }

    private ObjectData _inspectedObject;

    private void GetMoreData(string id)
    {
        App.Log.LogInfo($"[Object Inspector] GetMoreData for object with id {id}");
        if (_inspectedObject == null) return;

        // search in all tree an object with that id
        var selected = FindInside(_inspectedObject, id);
        if (selected == null)
        {
            App.Log.LogInfo($"[Object Inspector] object with id {id} not found in the inspected tree");
            return;
        }
        if (selected.Go == null)
        {
            App.Log.LogInfo($"[Object Inspector] object with id {id} has no GameObject reference");
            return;
        }

        var data = new List<ObjectExtraData>();
        
        switch (selected.Type)
        {
            case "Transform":
            {
                data.Add(new ObjectExtraData { K = "position", V = selected.Go.transform.localPosition.ToString() });
                data.Add(new ObjectExtraData { K = "rotation", V = selected.Go.transform.localEulerAngles.ToString() });
                data.Add(new ObjectExtraData { K = "scale", V = selected.Go.transform.localScale.ToString() });
                break;
            }
            case "Rigidbody":
            {
                var rigidbody = selected.Go.GetComponent<Rigidbody>();
                if (rigidbody == null) break;
                data.Add(new ObjectExtraData { K = "mass", V = rigidbody.mass.ToString(CultureInfo.InvariantCulture) });
                data.Add(new ObjectExtraData { K = "drag", V = rigidbody.drag.ToString(CultureInfo.InvariantCulture) });
                data.Add(new ObjectExtraData { K = "angularDrag", V = rigidbody.angularDrag.ToString(CultureInfo.InvariantCulture) });
                data.Add(new ObjectExtraData { K = "useGravity", V = rigidbody.useGravity.ToString() });
                data.Add(new ObjectExtraData { K = "isKinematic", V = rigidbody.isKinematic.ToString() });
                break;
            }
            case "Collider":
            {
                var collider = selected.Go.GetComponent<Collider>();
                if (collider == null) break;
                data.Add(new ObjectExtraData { K = "enabled", V = collider.enabled.ToString() });
                data.Add(new ObjectExtraData { K = "isTrigger", V = collider.isTrigger.ToString() });
                data.Add(new ObjectExtraData { K = "material", V = collider.material?.name ?? "null" });
                break;
            }
            case "MeshRenderer":
            {
                var mr = selected.Go.GetComponent<MeshRenderer>();
                if (mr == null) break;
                data.Add(new ObjectExtraData { K = "enabled", V = mr.enabled.ToString() });
                data.Add(new ObjectExtraData { K = "castShadows", V = mr.shadowCastingMode.ToString()});
                data.Add(new ObjectExtraData { K = "material", V = mr.material?.name ?? "null"});
                break;
            }
        }
        
        OverlayManager.PostMessage("inspectObjectExtra", data);
        App.Log.LogInfo($"[Object Inspector] sent extra data for object with id {id}");
        App.Log.LogInfo(data);
        
        return;

        ObjectData FindInside(ObjectData oData, string innerId)
        {
            if (oData.Id == innerId) return oData;
            
            foreach (var objectData in oData.Children)
            {
                if (objectData.Id == innerId)
                    return objectData;
                if (FindInside(objectData, innerId) is {} found)
                    return found;
            }

            return null;
        }
    }
    
    private CancellationTokenSource _cts = new();
    private const float ThresholdChange = 0.1f;
    private const float ThresholdChangeSquared = ThresholdChange * ThresholdChange;

    private int _lastSceneHandle = int.MinValue;

    /// <summary>
    /// The player and the truck belong to their sector scene. A truck that outlives that scene is
    /// exactly the state that used to flood the log with a NullReferenceException every frame, so
    /// every reference to the previous scene is dropped here and a surviving truck is reported
    /// loudly instead of being left to spam.
    /// </summary>
    /// <summary>
    /// The main menu means the player left the world, and leaving the world does not close the UDP
    /// connection by itself. The session is ended after the menu has been up for a moment, so a
    /// save loaded from the normal menu cannot inherit the old handshake and keep F2 alive in
    /// singleplayer. The delay keeps a menu that is still fading out from cutting a live session.
    /// </summary>
    private void CheckMainMenuSession()
    {
        if (!MainMenuButtons.HasMainMenu)
        {
            _inMainMenu = false;
            _mainMenuSince = 0f;
            return;
        }

        if (!_inMainMenu)
        {
            _inMainMenu = true;
            _mainMenuSince = Time.unscaledTime;
            HudPanel.Hide();
        }

        if (Time.unscaledTime - _mainMenuSince < 2f || !Network.IsConnected)
            return;

        Network.ResetSession("the player is back in the main menu");
    }

    private void CheckSceneBoundObjects()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.handle == _lastSceneHandle)
            return;

        _lastSceneHandle = scene.handle;

        if (_truck != null)
            App.Log.LogError("[GameEvents] The player truck outlived its scene; it has to stay owned by the sector, otherwise its scripts spam NullReferenceExceptions.");

        _player = null;
        _playerCam = null;
        _playerRigid = null;
        _playerLocation = null;
        _truck = null;
        _truckRigid = null;
        _starTruck = null;
        _loaded = false;

        // Other components resolve these again on the next sector arrival.
        PlayerState.Player = null;
        PlayerState.Truck = null;
        PlayerState.SpaceSuit = null;
    }
    
    #region Player Location updates
    
    private bool _pptRunning = false;

    /// <summary>
    /// Unity isn't thread-safe, so we will update the position outside the main thread
    /// to avoid stuck the Update thread
    /// </summary>
    /// <returns></returns>
    private void PlayerPositionThread()
    {
        if (_pptRunning) return;
        
        var ct = _cts.Token;
        Plugin.StartAttachedThread(() =>
        {
            _pptRunning = true;
            
            App.Log.LogInfo("PlayerPositionThread started");
            
            var lastX = 0f;
            var lastY = 0f;
            var lastZ = 0f;
            while (!ct.IsCancellationRequested && !Plugin.IsShuttingDown)
            {
                if (Network.NetId == -1)
                {
                    ct.WaitHandle.WaitOne(15);
                    continue;
                }

                var snapshot = _playerSnapshot;
                if (snapshot == null)
                {
                    ct.WaitHandle.WaitOne(250);
                    continue;
                }

                try
                {
                    if (snapshot.DistanceSquared(lastX, lastY, lastZ) > ThresholdChangeSquared)
                    {
                        Network.SendServerMessage(new UpdatePositionCmd
                        {
                            Position = snapshot.Position,
                            Rotation = snapshot.Rotation,
                            Velocity = snapshot.Velocity,
                            AngVel = snapshot.AngularVelocity,
                            IsTruck = false,
                            InSeat = false
                        }, PacketType.UpdatePosition);

                        lastX = snapshot.X;
                        lastY = snapshot.Y;
                        lastZ = snapshot.Z;
                    }
                }
                catch (Exception exception)
                {
                    App.Log.LogWarning("[Player] Position update skipped: " + exception.Message);
                    ct.WaitHandle.WaitOne(250);
                    continue;
                }

                ct.WaitHandle.WaitOne(15);
            }
            
            _pptRunning = false;
        });
    }
    
    #endregion

    #region Truck Location updates
    
    private bool _tptRunning = false;
    
    private void TruckPositionThread()
    {
        if (_tptRunning) return;
        
        var ct = _cts.Token;
        Plugin.StartAttachedThread(() =>
        {
            _tptRunning = true;
            
            App.Log.LogInfo("TruckPositionThread started");
            
            var lastX = 0f;
            var lastY = 0f;
            var lastZ = 0f;
            while (!ct.IsCancellationRequested && !Plugin.IsShuttingDown)
            {
                if (Network.NetId == -1)
                {
                    ct.WaitHandle.WaitOne(15);
                    continue;
                }

                var snapshot = _truckSnapshot;
                if (snapshot == null)
                {
                    ct.WaitHandle.WaitOne(250);
                    continue;
                }

                try
                {
                    if (snapshot.DistanceSquared(lastX, lastY, lastZ) > ThresholdChangeSquared)
                    {
                        Network.SendServerMessage(new UpdatePositionCmd
                        {
                            Position = snapshot.Position,
                            Rotation = snapshot.Rotation,
                            Velocity = snapshot.Velocity,
                            AngVel = snapshot.AngularVelocity,
                            IsTruck = true,
                            InSeat = false
                        }, PacketType.UpdatePosition);

                        lastX = snapshot.X;
                        lastY = snapshot.Y;
                        lastZ = snapshot.Z;
                    }
                }
                catch (Exception exception)
                {
                    App.Log.LogWarning("[Truck] Position update skipped: " + exception.Message);
                    ct.WaitHandle.WaitOne(250);
                    continue;
                }

                ct.WaitHandle.WaitOne(15);
            }
            
            _tptRunning = false;
        });
    }

    #endregion
    
    #region Pose snapshots

    /// <summary>
    /// The position threads run off the main thread, where touching a Unity object is illegal.
    /// They used to read the player and the truck directly, and once those objects were destroyed
    /// by a scene unload the il2cpp call crashed the whole process with an access violation inside
    /// coreclr. The main thread copies the pose into plain values and the threads only read those.
    /// </summary>
    private sealed class PoseSnapshot
    {
        public readonly global::StarTruckerMP.Shared.Vector3 Position;
        public readonly global::StarTruckerMP.Shared.Quaternion Rotation;
        public readonly global::StarTruckerMP.Shared.Vector3 Velocity;
        public readonly global::StarTruckerMP.Shared.Vector3 AngularVelocity;

        public PoseSnapshot(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity)
        {
            Position = ConvertToSharedVector3(position);
            Rotation = ConvertToSharedQuaternion(rotation);
            Velocity = ConvertToSharedVector3(velocity);
            AngularVelocity = ConvertToSharedVector3(angularVelocity);
        }

        public float X => Position.X;
        public float Y => Position.Y;
        public float Z => Position.Z;

        public float DistanceSquared(float x, float y, float z)
        {
            var dx = Position.X - x;
            var dy = Position.Y - y;
            var dz = Position.Z - z;
            return dx * dx + dy * dy + dz * dz;
        }
    }

    private volatile PoseSnapshot _playerSnapshot;
    private volatile PoseSnapshot _truckSnapshot;

    private void CapturePoses()
    {
        _playerSnapshot = CapturePose(_player, _playerRigid);
        _truckSnapshot = CapturePose(_truck, _truckRigid);
    }

    private static PoseSnapshot CapturePose(GameObject gameObject, Rigidbody body)
    {
        if (gameObject == null)
            return null;

        try
        {
            gameObject.transform.GetPositionAndRotation(out var position, out var rotation);
            var velocity = body == null ? Vector3.zero : body.velocity;
            var angularVelocity = body == null ? Vector3.zero : body.angularVelocity;
            return new PoseSnapshot(position, rotation, velocity, angularVelocity);
        }
        catch (Exception exception)
        {
            App.Log.LogWarning("[Pose] Skipped an object that is being destroyed: " + exception.Message);
            return null;
        }
    }

    private static global::StarTruckerMP.Shared.Vector3 ConvertToSharedVector3(Vector3 unityVector)
    {
        return new global::StarTruckerMP.Shared.Vector3
        {
            X = unityVector.x,
            Y = unityVector.y,
            Z = unityVector.z
        };
    }

    private static global::StarTruckerMP.Shared.Quaternion ConvertToSharedQuaternion(Quaternion unityQuaternion)
    {
        return new global::StarTruckerMP.Shared.Quaternion
        {
            X = unityQuaternion.x,
            Y = unityQuaternion.y,
            Z = unityQuaternion.z,
            W = unityQuaternion.w
        };
    }

    #endregion

    #region Recycle
    
    private void OnApplicationQuit()
    {
        Plugin.NotifyShuttingDown();

        if (!_cts.IsCancellationRequested)
            _cts.Cancel();
    }

    private void OnDestroy()
    {
        _cts.Cancel();
    }

    private void OnDisable()
    {
        if (!_cts.IsCancellationRequested)
            _cts.Cancel();
    }
    
    #endregion
}