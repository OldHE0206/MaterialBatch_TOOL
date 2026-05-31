using UnityEngine;
using UnityEditor;
using System.IO;

public class MaterialBatchCreator : EditorWindow
{
    private Object texRootFolderObj;
    private Object matSaveFolderObj;

    [MenuItem("工具/批量创建材质")]
    public static void ShowWindow()
    {
        GetWindow<MaterialBatchCreator>("材质批量生成工具");
    }

    private void OnGUI()
    {
        GUILayout.Space(10);
        GUILayout.Label("根据贴图子文件夹创建材质", EditorStyles.boldLabel);
        GUILayout.Space(10);

        // 贴图根目录
        GUILayout.Label("贴图根文件夹（内含子文件夹）:");
        texRootFolderObj = EditorGUILayout.ObjectField(
            texRootFolderObj, typeof(DefaultAsset), false);

        GUILayout.Space(5);

        // 材质保存目录
        GUILayout.Label("材质保存文件夹:");
        matSaveFolderObj = EditorGUILayout.ObjectField(
            matSaveFolderObj, typeof(DefaultAsset), false);

        GUILayout.Space(15);

        // 执行按钮
        if (GUILayout.Button("自动创建材质", GUILayout.Height(35)))
        {
            CreateMaterialsByFolder();
        }
    }

    private void CreateMaterialsByFolder()
    {
        // 1. 获取路径
        string texRootPath = AssetDatabase.GetAssetPath(texRootFolderObj);
        string matSavePath = AssetDatabase.GetAssetPath(matSaveFolderObj);

        // 校验
        if (!AssetDatabase.IsValidFolder(texRootPath))
        {
            EditorUtility.DisplayDialog("错误", "请选择有效的贴图根文件夹", "确定");
            return;
        }
        if (!AssetDatabase.IsValidFolder(matSavePath))
        {
            EditorUtility.DisplayDialog("错误", "请选择有效的材质保存文件夹", "确定");
            return;
        }

        // 2. 获取所有子文件夹
        string[] subFolders = AssetDatabase.GetSubFolders(texRootPath);

        if (subFolders == null || subFolders.Length == 0)
        {
            EditorUtility.DisplayDialog("提示", "贴图根目录下没有子文件夹", "确定");
            return;
        }

        int count = 0;

        // 3. 遍历创建材质
        foreach (string folderPath in subFolders)
        {
            string folderName = Path.GetFileName(folderPath);
            string matName = folderName + "_MS";
            string matPath = Path.Combine(matSavePath, matName + ".mat");

            // 已存在则跳过
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null)
            {
                Debug.Log($"已存在，跳过：{matName}");
                continue;
            }

            // 创建 URP Lit 材质
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                Debug.LogError("找不到 URP/Lit 着色器");
                continue;
            }

            Material newMat = new Material(litShader);
            AssetDatabase.CreateAsset(newMat, matPath);
            count++;
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("完成", $"成功创建 {count} 个材质球", "确定");
    }
}