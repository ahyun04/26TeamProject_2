using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using LockdownProtocol.Lobby;
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 게임의 네트워크 진입점(Entry Point).
/// NetworkRunner의 세션 시작·종료와 네트워크 씬 전환을 담당한다.
///
/// LobbyMenuUI, RoomManager, LobbyPlayerSpawner가 이 클래스를 전제로 작성되어 있다 -
/// CreateRoom()/JoinRoom()/LeaveRoom() 및 static OnPlayerJoinedEvent/OnPlayerLeftEvent.
///
/// NetworkRunner는 이 오브젝트가 아니라 매번 새로 만드는 별도의 자식 오브젝트에 둔다.
/// Fusion은 StartGame() 실패 시 NetworkRunner가 붙은 GameObject를 파괴하므로,
/// 이 오브젝트 자신과 분리해둬야 실패 후에도 재시도가 가능하다.
/// </summary>
public class NetworkBootstrap : MonoBehaviour, INetworkRunnerCallbacks
{
    [Header("Scene Settings")]
    [Tooltip("방 생성/참가 성공 시 이동할 씬 이름 (RoomManager가 존재하는 씬)")]
    [SerializeField] private string roomSceneName = "StandBy";

    [Tooltip("LeaveRoom() 호출 시 돌아갈 씬 이름")]
    [SerializeField] private string lobbySceneName = "Lobby";

    [SerializeField] private NetworkObject roomManagerPrefab;
    [SerializeField] private SessionDisconnectUIComponent disconnectUIPrefab; //연결 종료 안내창

    [Header("Voice")]
    [Tooltip("로비 씬에 미리 배치된 Recorder(내 마이크)")]
    [SerializeField] private Recorder primaryRecorder;

    private NetworkRunner _runner;
    private GameObject _runnerObject;
    private bool _sessionBusy;
    private bool _leaving;
    private string _roomName;
    private int _maxPlayers;
    private int killerCount = 1; //씬 전환 동안 유지할 확정 살인마 수
    private string gameplayMap = string.Empty; //대기실 복귀에도 유지할 확정 맵
    internal const string smallMapSceneName = "4~12"; //현재 선택 가능한 게임 맵

    internal static bool isGameplayScene(string sceneName) => sceneName == "GamePlay" || sceneName == smallMapSceneName; //공통 게임 UI와 연출의 씬 판별

    internal static bool tryGetMapScene(string map, out SceneRef scene) //허용된 맵과 실제 빌드 등록을 함께 확인
    {
        scene = default;
        if (map != smallMapSceneName) return false;
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            if (Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == map)
            {
                scene = SceneRef.FromIndex(i);
                return true;
            }
        return false;
    }
    private PlayerRef roomHost; //씬 전환 동안 유지할 방장
    private readonly Dictionary<PlayerRef, (string nickname, int joinOrder)> lobbyIdentities = new(); //현재 세션의 참가자 이름과 입장 순서
    private bool _isPrivate;
    private bool sessionConnected; //실제 방 입장 여부
    private bool disconnected; //연결 종료 안내 중복 방지
    private bool returningToRoom; //대기실 복귀 중복 방지
    private bool expAwarded; //이번 게임의 경험치 지급 중복 방지
    private bool _isMigrating; //방장 이탈로 호스트 마이그레이션 진행 중 (이 동안은 연결 종료 안내를 띄우지 않음)
    private SessionDisconnectUIComponent disconnectUI; //현재 연결 종료 안내창
    private GameResultFeedbackComponent resultFeedback; //씬 전환을 넘어 유지하는 본인 결과 화면

    public static event Action<NetworkRunner, PlayerRef> OnPlayerJoinedEvent;
    public static event Action<NetworkRunner, PlayerRef> OnPlayerLeftEvent;
    public static event Action<NetworkRunner> OnSceneLoadDoneEvent;
    public static event Action<NetworkRunner> OnSceneLoadStartEvent; //모든 접속자에게 씬 로드 시작을 알림 (로딩 화면용)

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        if (disconnectUIPrefab != null)
        {
            disconnectUI = Instantiate(disconnectUIPrefab, transform);
            disconnectUI.initialize(this);
        }
    }

    /// <summary>방 생성 (Host). 성공 시 RoomManager를 초기화한다.</summary>
    public async Task<StartGameResult> CreateRoom(string roomName, int maxPlayers, bool isPrivate)
    {
        // 기획서: 방마다 8자리 영숫자 초대 코드를 생성. Fusion SessionName을 곧 초대 코드로 쓰므로
        // 코드 -> 방 매핑은 Photon이 보장하고, 같은 코드가 이미 있으면(GameIdAlreadyExists) 새 코드로 재시도한다.
        StartGameResult result = default;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            string code = GenerateInviteCode();
            result = await StartSession(GameMode.Host, code, maxPlayers, isPrivate, roomName);
            if (result.Ok || result.ShutdownReason != ShutdownReason.GameIdAlreadyExists)
                break;
        }
        return result;
    }

    /// <summary>초대 코드로 기존 방에 참가 (Client). 코드는 대소문자 구분 없음.</summary>
    public async Task<StartGameResult> JoinRoom(string inviteCode)
    {
        string code = (inviteCode ?? string.Empty).Trim().ToLowerInvariant();

        // 방장 이탈 직후에는 새 방장이 방을 다시 여는 몇 초 동안 방이 안 보이거나 닫혀 있을 수 있어 짧게 재시도한다
        StartGameResult result = default;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            result = await StartSessionWithTimeout(code, 15);
            if (result.Ok) break;

            Debug.LogWarning($"[NetworkBootstrap] JoinRoom 실패 ({attempt + 1}/3): {result.ShutdownReason} / {result.ErrorMessage}");
            if (result.ShutdownReason != ShutdownReason.GameNotFound && result.ShutdownReason != ShutdownReason.GameClosed)
                break;
            await Task.Delay(1500);
        }
        return result;
    }

    private async Task<StartGameResult> StartSessionWithTimeout(string code, int seconds) //입장이 끝나지 않고 멈추는 경우 대비
    {
        Task<StartGameResult> task = StartSession(GameMode.Client, code, 0);
        if (await Task.WhenAny(task, Task.Delay(seconds * 1000)) == task)
        {
            StartGameResult joined = await task;
            if (!joined.Ok) return joined;

            // 입장은 됐는데 씬이 안 넘어오는 경우를 감지 (최대 10초)
            for (int i = 0; i < 100 && !disconnected; i++)
            {
                if (SceneManager.GetActiveScene().name == roomSceneName) return joined;
                await Task.Delay(100);
            }
            if (disconnected) return joined;

            Debug.LogError($"[NetworkBootstrap] 입장은 됐지만 '{roomSceneName}' 씬으로 넘어오지 않았습니다. 현재 씬: '{SceneManager.GetActiveScene().name}'");
            try { if (_runner != null) _ = _runner.Shutdown(); }
            catch (Exception exception) { Debug.LogException(exception); }
            throw new TimeoutException("대기실로 이동하지 못했습니다. 잠시 후 다시 시도해 주세요.");
        }

        Debug.LogError($"[NetworkBootstrap] JoinRoom이 {seconds}초 안에 끝나지 않아 중단합니다. (방은 찾았지만 씬/세션 동기화가 끝나지 않은 상태)");
        try { if (_runner != null) _ = _runner.Shutdown(); }
        catch (Exception exception) { Debug.LogException(exception); }
        throw new TimeoutException("입장 시간이 초과되었습니다. 잠시 후 다시 시도해 주세요.");
    }

    private const string InviteCodeChars = "abcdefghijklmnopqrstuvwxyz0123456789";

    private static string GenerateInviteCode()
    {
        var chars = new char[8];
        for (int i = 0; i < chars.Length; i++)
            chars[i] = InviteCodeChars[UnityEngine.Random.Range(0, InviteCodeChars.Length)];
        return new string(chars);
    }

    /// <summary>세션 종료 후 로비 씬으로 복귀.</summary>
    public async void LeaveRoom()
    {
        if (_leaving) return;
        _leaving = true;
        Debug.Log("[NetworkBootstrap] LeaveRoom 시작");

        try { GetSceneRefByName(lobbySceneName); } // 로비 씬이 없으면 세션을 끊기 전에 중단
        catch (Exception exception)
        {
            _leaving = false;
            Debug.LogException(exception);
            return;
        }

        // 이후 단계 중 하나가 실패해도 로비 이동까지는 반드시 진행한다
        // (예전에는 중간 예외 하나로 로비 이동이 통째로 취소되어 StandBy에 남을 수 있었음)
        try { clearGameResult(); }
        catch (Exception exception) { Debug.LogException(exception); }

        try
        {
            if (_runner != null)
            {
                Task shutdown = _runner.Shutdown();
                // Shutdown이 끝나지 않아도 5초 뒤에는 로비로 이동
                if (await Task.WhenAny(shutdown, Task.Delay(5000)) != shutdown)
                    Debug.LogWarning("[NetworkBootstrap] LeaveRoom: Shutdown이 5초 안에 끝나지 않아 로비로 이동합니다.");
                else
                    Debug.Log("[NetworkBootstrap] LeaveRoom: Shutdown 완료");
            }
        }
        catch (Exception exception) { Debug.LogException(exception); }

        try { LockdownProtocol.Lobby.Invite.GlobalLobbyInviteTransport.Instance?.UpdateLocalRoomStatus(false, null, false); }
        catch (Exception exception) { Debug.LogException(exception); }

        try
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log("[NetworkBootstrap] LeaveRoom: 로비 씬 로드");
            SceneManager.LoadScene(lobbySceneName);
            Destroy(gameObject);
        }
        catch (Exception exception)
        {
            _leaving = false;
            Debug.LogException(exception);
        }
    }

    private async Task<StartGameResult> StartSession(GameMode mode, string sessionName, int maxPlayers, bool isPrivate = false, string roomName = null)
    {
        if (_sessionBusy || (_runner != null && _runner.IsRunning))
            throw new InvalidOperationException("이미 방에 연결 중이거나 참가 중입니다.");
        if (mode == GameMode.Host && roomManagerPrefab == null)
            throw new InvalidOperationException("RoomManager Prefab이 연결되지 않았습니다.");
        SceneRef roomScene = GetSceneRefByName(roomSceneName);
        GetSceneRefByName(lobbySceneName);

        _sessionBusy = true;
        _roomName = roomName ?? sessionName;
        _maxPlayers = Mathf.Clamp(maxPlayers, RoomManager.AbsoluteMinPlayers, RoomManager.AbsoluteMaxPlayers);
        killerCount = 1;
        gameplayMap = string.Empty;
        expAwarded = false;
        _isPrivate = isPrivate;
        try
        {
            sessionConnected = false;
            disconnected = false;
            PrepareRunner();

            var args = new StartGameArgs
            {
                GameMode = mode,
                SessionName = sessionName,
                Scene = roomScene,
                SceneManager = _runnerObject.GetComponent<NetworkSceneManagerDefault>(),
                EnableClientSessionCreation = false
            };

            if (mode == GameMode.Host && maxPlayers > 0)
            {
                args.PlayerCount = RoomManager.AbsoluteMaxPlayers; //변경 가능한 최대 정원 예약, 실제 입장은 RoomManager의 논리 정원으로 제한
            }

            if (mode == GameMode.Host)
            {
                args.IsVisible = !isPrivate; //비공개 방은 방 목록(빠른 입장)에 보이지 않는다. 초대 코드로는 입장 가능
                args.SessionProperties = new Dictionary<string, SessionProperty>
                {
                    ["n"] = _roomName, //방 목록에 표시할 방 이름
                    ["m"] = _maxPlayers //방 목록에 표시할 최대 인원
                };
            }

            StartGameResult result = await _runner.StartGame(args);
            sessionConnected = result.Ok && !disconnected;
            return result;
        }
        finally
        {
            _sessionBusy = false;
        }
    }

    /// <summary>NetworkRunner와 연동 컴포넌트를 담을 새 자식 오브젝트를 매 시도마다 새로 만든다.</summary>
    private void PrepareRunner()
    {
        lobbyIdentities.Clear();
        roomHost = PlayerRef.None;
        if (_runnerObject != null)
        {
            Destroy(_runnerObject);
        }

        _runnerObject = new GameObject("NetworkRunner (Dynamic)");
        _runnerObject.transform.SetParent(transform);

        _runner = _runnerObject.AddComponent<NetworkRunner>();
        _runnerObject.AddComponent<NetworkSceneManagerDefault>();

        var voiceClient = _runnerObject.AddComponent<FusionVoiceClient>();
        voiceClient.PrimaryRecorder = primaryRecorder;
        _runner.AddCallbacks(voiceClient); //방 입장·퇴장 알림을 음성 연결에도 전달
        // UsePrimaryRecorder는 읽기 전용이라 코드로 못 바꾼다. AddComponent로 새로 만들면
        // bool 기본값이 false라 원하는 상태(꺼짐) 그대로다 - VoiceNetworkObject가 스폰 시점에 바인딩한다.

        _runner.ProvideInput = true;

        // NetworkRunner가 이 오브젝트와 다른 GameObject에 있어 자동 콜백 탐색 대상이 아니므로 수동 등록한다.
        _runner.AddCallbacks(this);

        // PlayerInputProvider(실제 입력을 채워 넣는 스크립트)도 같은 이유로 수동 등록이 필요하다.
        // 씬 어딘가에 배치되어 있다고 가정하고 찾는다.
        var inputProvider = FindObjectOfType<PlayerInputProvider>();
        if (inputProvider != null)
        {
            _runner.AddCallbacks(inputProvider);
        }
        else
        {
            Debug.LogWarning("[NetworkBootstrap] PlayerInputProvider를 씬에서 찾을 수 없습니다. 입력이 전달되지 않습니다.");
        }
    }

    /// <summary>빌드 인덱스 대신 이름으로 씬을 찾는다 (인덱스는 자주 바뀌어 불안정하다).</summary>
    private static SceneRef GetSceneRefByName(string sceneName)
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string name = Path.GetFileNameWithoutExtension(path);
            if (name == sceneName)
            {
                return SceneRef.FromIndex(i);
            }
        }

        throw new InvalidOperationException($"씬 '{sceneName}'을 Build Settings에서 찾을 수 없습니다.");
    }

    internal void retainRoomSettings(RoomManager room) //게임 씬에서 방 오브젝트가 사라지기 전에 확정 설정 보존
    {
        if (_runner == null || room == null || room.Object == null ||
            !room.Object.IsValid || room.Runner != _runner) return;
        if (!room.RoomName.Equals(_roomName)) _roomName = room.RoomName.ToString();
        _maxPlayers = room.MaxPlayerCount;
        killerCount = room.KillerCount;
        gameplayMap = room.GameplayMap.ToString();
        _isPrivate = room.IsPrivate;
        roomHost = room.HostPlayerId;
    }

    internal void retainLobbyIdentity(LobbyPlayerController player) //대기실 객체가 제거되기 전에 확정 참가자 정보 보관
    {
        if (player == null || player.Object == null || !player.Object.IsValid || player.Runner != _runner ||
            SceneManager.GetActiveScene().name != roomSceneName) return;
        PlayerRef actor = player.Object.InputAuthority; //정보가 속한 참가자
        string nickname = player.Nickname.ToString(); //복제된 참가자 이름
        if (string.IsNullOrEmpty(nickname) && lobbyIdentities.TryGetValue(actor, out var previous)) nickname = previous.nickname;
        lobbyIdentities[actor] = (nickname, player.JoinOrder);
    }

    internal (string nickname, int joinOrder) getLobbyIdentity(PlayerRef player) //같은 세션에서 보존한 표시용 참가자 정보 조회
    {
        bool retained = lobbyIdentities.TryGetValue(player, out var identity); //보존한 표시 정보 유무
        return (string.IsNullOrEmpty(identity.nickname) ? $"Player_{player.PlayerId}" : identity.nickname,
            retained ? identity.joinOrder : int.MaxValue);
    }

    internal bool tryGetRoomSession(out NetworkRunner runner, out string roomName, out int maximum, out PlayerRef host) //게임 중 목록이 사용할 현재 세션과 확정 방 정보
    {
        runner = _runner;
        roomName = _roomName;
        maximum = _maxPlayers;
        host = roomHost;
        return runner != null && runner.IsRunning && sessionConnected && !disconnected && !_leaving && !_isMigrating;
    }

    internal int getKillerCount(NetworkRunner source) //같은 세션의 게임 씬에서 확정 규칙 조회
    {
        return source != null && source == _runner ? killerCount : 1;
    }

    internal bool prepareGameResult(NetworkRunner source, PlayerRole role, PlayerResult result) //같은 세션의 본인 결과와 검은 화면 보관
    {
        if (source != _runner || _runner == null || !_runner.IsRunning || _leaving || disconnected) return false;
        awardExperience(result); //본인 결과가 확정된 시점에 경험치 지급 (게임당 한 번)
        if (resultFeedback != null) return true;
        GameResultUI ui = FindFirstObjectByType<GameResultUI>(); //기존 게임 결과 표시 진입점
        resultFeedback = ui != null ? ui.prepareResult(source, role, result) : null;
        if (resultFeedback == null) Debug.LogError("[NetworkBootstrap] 종료 화면을 준비할 수 없습니다.");
        return resultFeedback != null;
    }

    private void awardExperience(PlayerResult result) //승리 150 / 패배 20 경험치를 게임당 한 번만 지급
    {
        if (expAwarded || (result != PlayerResult.Win && result != PlayerResult.Lose)) return;
        expAwarded = true;
        PlayerLevelService.addGameResult(result == PlayerResult.Win);
    }

    internal async void returnAfterGameEnd(GameEndSystem gameEnd) //확정 결과가 전달된 게임의 자동 대기실 복귀
    {
        if (_runner == null || gameEnd == null || gameEnd.Object == null || !gameEnd.Object.IsValid ||
            gameEnd.Runner != _runner || !gameEnd.IsGameEnded) return;
        await returnToStandBy();
    }

    private void clearGameResult() //퇴장과 연결 실패 시 검은 화면 제거
    {
        if (resultFeedback != null) resultFeedback.cancel();
        resultFeedback = null;
    }

    private void OnDestroy() //세션 진입점이 제거될 때 남은 결과 화면 정리
    {
        clearGameResult();
    }

    internal async Task<bool> returnToStandBy() //종료된 게임의 참가자들을 방장 권한으로 대기실에 복귀
    {
        if (_runner == null || !_runner.IsRunning || !_runner.IsServer ||
            _leaving || disconnected || returningToRoom)
            return false;

        GameEndSystem gameEnd = FindFirstObjectByType<GameEndSystem>();
        if (gameEnd == null || gameEnd.Object == null || !gameEnd.Object.IsValid ||
            gameEnd.Runner != _runner || !gameEnd.IsGameEnded)
            return false;

        returningToRoom = true;
        try
        {
            SceneRef roomScene = GetSceneRefByName(roomSceneName);
            RoomManager room = RoomManager.Instance; //같은 방에서 적용한 정원을 복귀 후에도 유지
            if (room != null && room.Object != null && room.Object.IsValid && room.Runner == _runner)
            {
                _maxPlayers = room.MaxPlayerCount;
                killerCount = room.KillerCount;
                gameplayMap = room.GameplayMap.ToString();
            }
            RoomManager.Instance?.SetRoomState(RoomManager.RoomState.Ending);
            foreach (PlayerRef player in _runner.ActivePlayers)
            {
                NetworkObject playerObject = _runner.GetPlayerObject(player);
                if (playerObject != null && playerObject.IsValid)
                    _runner.Despawn(playerObject);
            }

            await _runner.LoadScene(roomScene, LoadSceneMode.Single);
            return !disconnected;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            showDisconnect("대기실로 이동할 수 없습니다.\n로비로 돌아가 다시 참가해 주세요.");
            return false;
        }
        finally
        {
            returningToRoom = false;
        }
    }

    private void showDisconnect(string message) //연결 종료 상태와 로비 복귀 안내를 갱신
    {
        if (_leaving || disconnected)
            return;

        disconnected = true;
        clearGameResult();
        sessionConnected = false;
        LockdownProtocol.Lobby.Invite.GlobalLobbyInviteTransport.Instance?.UpdateLocalRoomStatus(false, null, false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (disconnectUI != null)
            disconnectUI.show(message);
        else
        {
            Debug.LogError("[NetworkBootstrap] 연결 종료 안내 프리팹이 연결되지 않았습니다.");
            LeaveRoom();
        }
    }

    #region INetworkRunnerCallbacks

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        OnPlayerJoinedEvent?.Invoke(runner, player);
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (runner == _runner) lobbyIdentities.Remove(player);
        OnPlayerLeftEvent?.Invoke(runner, player);
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        Debug.Log($"[NetworkBootstrap] OnShutdown: {shutdownReason}");
        if (_isMigrating || shutdownReason == ShutdownReason.HostMigration)
            return;
        if (runner == _runner && sessionConnected)
            showDisconnect("방장과의 연결이 종료되었습니다.\n로비로 돌아가 다시 참가해 주세요.");
    }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        Debug.Log($"[NetworkBootstrap] OnDisconnectedFromServer: {reason}");
        if (_isMigrating)
            return;
        if (runner == _runner && sessionConnected)
            showDisconnect("방장과의 연결이 종료되었습니다.\n로비로 돌아가 다시 참가해 주세요.");
    }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    /// <summary>
    /// 방장(Fusion Host)이 나가면 남은 사람 중 한 명이 새 Host로 승격되고 모든 피어에서 이 콜백이 불린다.
    /// 기존 Runner를 끄고 마이그레이션 토큰으로 새 Runner(+음성 클라이언트)를 시작해 방을 이어간다.
    /// 마이그레이션 자체가 실패하면 예전처럼 연결 종료 안내를 띄운다.
    /// (NetworkProjectConfig의 "Enable Host Migration"이 켜져 있어야 이 콜백이 불린다)
    /// </summary>
    public async void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
    {
        Debug.Log($"[NetworkBootstrap] OnHostMigration 호출됨 (새 역할: {hostMigrationToken.GameMode})");
        if (runner != _runner || !sessionConnected || _leaving || disconnected || _isMigrating)
            return;

        _isMigrating = true;
        string migratedSessionName = runner.SessionInfo != null ? runner.SessionInfo.Name : null; //마이그레이션 후에도 같은 초대 코드를 유지
        try
        {
            // 이 오브젝트(NetworkBootstrap)가 같이 파괴되지 않도록 destroyGameObject: false
            await runner.Shutdown(destroyGameObject: false, shutdownReason: ShutdownReason.HostMigration);

            // 옛 세션의 오브젝트는 모두 사라졌으므로 스포너가 들고 있던 참조/입장 순서를 초기화
            FindFirstObjectByType<LobbyPlayerSpawner>()?.ResetForHostMigration();

            PrepareRunner(); // 옛 Runner 오브젝트를 지우고 새 Runner + FusionVoiceClient 생성

            var args = new StartGameArgs
            {
                HostMigrationToken = hostMigrationToken,
                HostMigrationResume = HostMigrationResume,
                SceneManager = _runnerObject.GetComponent<NetworkSceneManagerDefault>()
            };
            // 새 방장이 되는 쪽은 정원을 다시 예약해 둔다 (빠지면 마이그레이션 뒤 방에 다시 들어올 수 없는 경우가 있음)
            if (hostMigrationToken.GameMode == GameMode.Host)
            {
                args.PlayerCount = RoomManager.AbsoluteMaxPlayers;
                if (!string.IsNullOrEmpty(migratedSessionName)) args.SessionName = migratedSessionName;
                // 방 목록용 속성 키를 미리 만들어 둔다 (값은 마이그레이션 뒤 PublishSessionInfo 에서 실제 값으로 갱신)
                args.SessionProperties = new Dictionary<string, SessionProperty>
                {
                    ["n"] = string.IsNullOrEmpty(_roomName) ? "room" : _roomName,
                    ["m"] = Mathf.Max(_maxPlayers, RoomManager.AbsoluteMinPlayers)
                };
            }

            StartGameResult result = await _runner.StartGame(args);

            if (!result.Ok)
            {
                Debug.LogError($"[NetworkBootstrap] 호스트 마이그레이션 StartGame 실패: {result.ShutdownReason} / {result.ErrorMessage}");
                _isMigrating = false;
                showDisconnect("방장이 퇴장하여 방이 종료되었습니다.\n로비로 돌아가 다시 참가해 주세요.");
            }
            else if (_runner.IsServer)
            {
                SessionInfo info = _runner.SessionInfo;
                Debug.Log($"[NetworkBootstrap] 마이그레이션 완료: 세션 '{info.Name}', 열림 {info.IsOpen}, 공개 {info.IsVisible}, 최대 {info.MaxPlayers}, 현재 {info.PlayerCount}, 씬 '{_runner.SceneManager?.MainRunnerScene.name}'");
                RoomManager room = RoomManager.Instance; //마이그레이션 직후 방을 다시 입장 가능 상태로
                if (room != null && room.Object != null && room.Object.IsValid && room.Runner == _runner)
                {
                    room.SetRoomState(RoomManager.RoomState.Waiting);
                    room.PublishSessionInfo(); //방 목록의 이름/인원/공개 여부를 실제 값으로 갱신
                }
                await reloadRoomSceneAfterMigration();
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            _isMigrating = false;
            showDisconnect("방장이 퇴장하여 방이 종료되었습니다.\n로비로 돌아가 다시 참가해 주세요.");
        }
        finally
        {
            _isMigrating = false;
        }
    }

    /// <summary>
    /// 마이그레이션 직후 새 방장이 대기실(StandBy)을 다시 로드해 "현재 네트워크 씬" 정보를 새로 만든다.
    /// 이걸 안 하면 이후 입장하는 사람이 씬 정보를 못 받아 로비에서 "입장 중"으로 멈춘다.
    /// 옛 플레이어 오브젝트는 복구되지 않으므로 먼저 정리하고, 씬 로드 뒤 LobbyPlayerSpawner가 다시 스폰한다.
    /// </summary>
    private async Task reloadRoomSceneAfterMigration()
    {
        try
        {
            foreach (LobbyPlayerController lobbyPlayer in FindObjectsByType<LobbyPlayerController>(FindObjectsSortMode.None))
                despawnIfOwned(lobbyPlayer.Object);
            foreach (PlayerHealth gamePlayer in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
                despawnIfOwned(gamePlayer.Object);

            await _runner.LoadScene(GetSceneRefByName(roomSceneName), LoadSceneMode.Single);
            Debug.Log($"[NetworkBootstrap] 마이그레이션 후 대기실 씬 재설정 완료 (씬 '{_runner.SceneManager?.MainRunnerScene.name}')");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private void despawnIfOwned(NetworkObject networkObject)
    {
        if (networkObject != null && networkObject.IsValid && networkObject.Runner == _runner)
            _runner.Despawn(networkObject);
    }

    /// <summary>새 Host에서만, 시뮬레이션 재개 직전에 불린다. 방 싱글턴(RoomManager 프리팹)만 복구한다.
    /// 플레이어 오브젝트는 복구하지 않는다 - 새 세션에서 OnPlayerJoined가 다시 불리면
    /// LobbyPlayerSpawner가 새로 스폰한다(옛 PlayerRef/입력 권한을 그대로 믿을 수 없음).</summary>
    private void HostMigrationResume(NetworkRunner runner)
    {
        foreach (var resumeNO in runner.GetResumeSnapshotNetworkObjects())
        {
            if (!resumeNO.TryGetBehaviour<RoomManager>(out _)) continue;

            NetworkObject spawned = runner.Spawn(resumeNO, onBeforeSpawned: (r, newNO) =>
            {
                newNO.CopyStateFrom(resumeNO);
            });

            var room = spawned.GetComponent<RoomManager>();
            if (room != null)
            {
                // 새 Host가 원래 클라이언트였다면 _roomName/_maxPlayers/_isPrivate가 비어 있거나 기본값이다.
                // OnSceneLoadDone에서 InitializeRoom이 다시 불려도 값이 덮어써지지 않도록 복구된 값으로 맞춰둔다.
                _roomName = room.RoomName.ToString();
                _maxPlayers = room.MaxPlayerCount;
                killerCount = room.KillerCount;
                gameplayMap = room.GameplayMap.ToString();
                _isPrivate = room.IsPrivate;
                room.RecoverAfterHostMigration(runner.LocalPlayer);
            }

            spawned.GetComponent<LobbyGameStartManager>()?.ResetAfterMigration();
            Debug.Log($"[NetworkBootstrap] 방 정보 복구 완료. 새 방장: {runner.LocalPlayer}");
            break;
        }
    }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner)
    {
        if (runner != _runner || disconnected || _leaving)
            return;
        sessionConnected = true;
        if (runner.SceneManager != null && isGameplayScene(runner.SceneManager.MainRunnerScene.name)) expAwarded = false; //새 게임 시작
        if (runner.IsServer && SceneManager.GetSceneByName(roomSceneName).isLoaded)
        {
            var room = RoomManager.Instance;
            if (room == null || room.Runner != runner)
            {
                if (roomManagerPrefab == null)
                {
                    Debug.LogError("RoomManager Prefab이 연결되지 않았습니다.");
                    return;
                }
                room = runner.Spawn(roomManagerPrefab).GetComponent<RoomManager>();
            }
            room.InitializeRoom(_roomName, _maxPlayers, _isPrivate, runner.LocalPlayer);
            room.restoreKillerCount(killerCount);
            room.restoreGameplayMap(gameplayMap);
        }
        OnSceneLoadDoneEvent?.Invoke(runner);
        if (resultFeedback != null && runner.SceneManager != null && runner.SceneManager.MainRunnerScene.name == roomSceneName)
            resultFeedback.showAfterSceneLoad(runner, roomSceneName);
    }
    public void OnSceneLoadStart(NetworkRunner runner) //각 클라이언트가 씬 제거 전에 확정 규칙 보관
    {
        if (runner == _runner) retainRoomSettings(RoomManager.Instance);
        if (runner == _runner) OnSceneLoadStartEvent?.Invoke(runner);
    }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }

    #endregion
}