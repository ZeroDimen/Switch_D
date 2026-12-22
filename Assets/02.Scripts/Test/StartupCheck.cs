using System.IO;
using UnityEngine;

public static class StartupCheck
{
    const string RequiredKey = "Code";
    const string RequiredValue = "2019";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Check()
    {
        // 빌드: 실행 파일이 있는 폴더 / 에디터: 프로젝트 맨 위 폴더
        string path = Path.Combine(Application.dataPath, "..", ".env");

        if (IsValid(path)) return;

        Debug.LogError("실행에 필요한 .env 설정이 없어 종료합니다.");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 에디터: 플레이 중지
#else
        Application.Quit();                              // 빌드: 프로그램 종료
#endif
    }

    static bool IsValid(string path)
    {
        if (!File.Exists(path)) return false;

        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("#")) continue;

            int i = line.IndexOf('=');
            if (i <= 0) continue;

            string key = line.Substring(0, i).Trim();
            string value = line.Substring(i + 1).Trim();

            if (key == RequiredKey && value == RequiredValue) return true;
        }
        return false;
    }
}