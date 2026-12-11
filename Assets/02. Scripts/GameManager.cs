using System.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;

public enum ViewMode
{
    View3D,
    View2D,
}

[DefaultExecutionOrder(-100)]

public class GameManager : Singleton<GameManager>
{
    public Player player { get; private set; }

    public ViewMode currentViewMode { get; private set; } = ViewMode.View3D;

    public LaneManager laneManager { get; private set; }
    public int laneLength => laneManager.laneLength;

    public float mapSpeed = 5f;

    [SerializeField] private Vector3 generatePos = Vector3.forward * 20;
    [SerializeField] private Vector3 disposePos = Vector3.back * 20;
    public Vector3 GeneratePos => generatePos;
    public Vector3 DisposePos => disposePos;

    // 전환 임계값은 LaneManager의 PatternSetSO에서 관리
    public float threshold2DView => laneManager.patternSet.threshold2DView;
    public float threshold3DView => laneManager.patternSet.threshold3DView;
    [Range(1, 16)] public int pixelateIntensity2D = 7;

    [SerializeField] private string titleSceneName = "Title";
    [SerializeField] private string deadCutsceneName = "Deadcutscene";
    [Tooltip("사망 글리치 연출 시간. 이 동안 컷씬 씬을 백그라운드로 로드")]
    [SerializeField] private float deathSceneDelay = 1.5f;
    // PlayerPrefs int, 1이면 사망 컷씬 없이 바로 Title (설정 메뉴 토글)
    public const string SkipDeadCutsceneKey = "Settings.SkipDeadCutscene";
    private bool returningToTitle;


    private void Start()
    {
        player ??= FindAnyObjectByType<Player>();
        laneManager ??= FindAnyObjectByType<LaneManager>();
    }


    public void ChangeViewMode(ViewMode viewMode, float changeTime = 0.5f)
    {
        if(viewMode == currentViewMode)
            return;

        if (viewMode == ViewMode.View2D)
        {
            CameraManager.Instance.FadeGlitch(1f, 0.002f, changeTime);
            CameraManager.Instance.SetPixelateIntensity(pixelateIntensity2D);
            player.ChangeLane(laneLength - 1, true);
        }
        else
        {
            CameraManager.Instance.SetPixelateIntensity(1);
        }

        CameraManager.Instance.SwitchCamera(viewMode, changeTime);
        currentViewMode = viewMode;
    }

    // ESC 메뉴의 타이틀로 나가기
    public void ReturnToTitle()
    {
        if (returningToTitle)
            return;
        returningToTitle = true;

        ResetGlobalState(CameraManager.Instance);
        Addressables.LoadSceneAsync(titleSceneName);
    }

    // 사망 시 Player가 호출. 글리치 연출(deathSceneDelay) 동안 컷씬 씬을 백그라운드로 로드해 두고, 끝나면 활성화만 한다
    public void OnPlayerDied()
    {
        if (returningToTitle)
            return;
        returningToTitle = true;

        // 컷씬 씬이 activateOnLoad:false로 대기하는 동안 다른 씬 로드는 큐에서 막히므로 ESC 메뉴(타이틀로 나가기)를 차단
        var stack = FindAnyObjectByType<UIStack>();
        if (stack != null)
            stack.enabled = false;

        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        bool skip = PlayerPrefs.GetInt(SkipDeadCutsceneKey, 0) == 1;
        var handle = skip ? default
            : Addressables.LoadSceneAsync(deadCutsceneName, LoadSceneMode.Single, activateOnLoad: false);

        yield return new WaitForSeconds(deathSceneDelay);

        if (skip)
        {
            ResetGlobalState(CameraManager.Instance);
            Addressables.LoadSceneAsync(titleSceneName);
            yield break;
        }

        yield return handle;

        // 활성화 프레임(씬 통합 + GameScene 언로드)은 한 프레임이 길게 멈춘다(에디터 약 0.3초).
        // 글리치가 켜진 화면에서 멈추도록 리셋은 활성화 완료 콜백(컷씬 첫 렌더 전)에서 한다.
        // 콜백 시점엔 GameManager/CameraManager가 파괴돼 있어 Instance를 부르면 자동 생성되므로 미리 잡아 둔 참조를 쓴다
        // (Set* 메서드는 렌더러 에셋만 건드려 파괴된 컴포넌트에서도 동작)
        var cam = CameraManager.Instance;
        handle.Result.ActivateAsync().completed += _ => ResetGlobalState(cam);
    }

    // 렌더러 에셋 값(픽셀화/글리치)은 에셋에 저장되고 다른 씬 카메라에도 적용되므로, 씬을 떠나기 전에 기본값으로 되돌린다
    private static void ResetGlobalState(CameraManager cam)
    {
        Time.timeScale = 1f;
        cam.SetPixelateIntensity(1);
        cam.SetGlitch(0.002f);
        PlayerPrefs.Save();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawSphere(generatePos, 0.5f);
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(disposePos, 0.5f);
    }

}
