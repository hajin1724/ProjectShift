using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private string gameScenePath;

    public void StartGame()
    {
        // 씬 경로는 Inspector에서 바꿀 수 있고, 씬 목록에 등록되어 있어야 합니다.
        var buildIndex = SceneUtility.GetBuildIndexByScenePath(gameScenePath);
        if (buildIndex < 0)
        {
            Debug.LogError($"게임 씬을 로드할 수 없습니다. Build Profiles의 씬 목록을 확인하세요. ({gameScenePath})", this);
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(buildIndex);
    }

    public void QuitGame()
    {
        // 에디터에서는 Play 모드를 유지하고 클릭 결과만 Console에 남깁니다.
#if UNITY_EDITOR
        Debug.Log("메인 메뉴에서 종료 버튼을 눌렀습니다.", this);
#else
        Application.Quit();
#endif
    }
}
