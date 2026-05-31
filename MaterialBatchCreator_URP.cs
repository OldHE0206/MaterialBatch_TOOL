using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

public class MaterialTextureAutoBind : EditorWindow
{
    // 文件夹引用（拖拽选择，比路径输入更直观）
    private Object _texRootFolder;
    private Object _matSaveFolder;

    // 贴图关键词与材质属性映射表（可自行扩展）
    private readonly Dictionary<string, string> _texPropertyMap = new Dictionary<string, string>()
    {
        { "albedo", "_BaseMap" },
        { "albedotransparency", "_BaseMap" },
        { "base", "_BaseMap" },
        { "basecolor", "_BaseMap" },
        { "normal", "_BumpMap" },
        { "normalmap", "_BumpMap" },
        { "nrm", "_BumpMap" },
        { "metallic", "_MetallicGlossMap" },
        { "metallicsmoothness", "_MetallicGlossMap" },
        { "metal", "_MetallicGlossMap" },
        { "ao", "_OcclusionMap" },
        { "ambientocclusion", "_OcclusionMap" },
        { "occlusion", "_OcclusionMap" },
        { "emission", "_EmissionMap" },
        { "emissive", "_EmissionMap" }
    };

    // 支持的贴图文件后缀
    private readonly string[] _texExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".exr", ".hdr", ".bmp" };

    #region 窗口入口 & UI 绘制
    [MenuItem("工具/材质&贴图自动绑定工具")]
    public static void OpenToolWindow()
    {
        GetWindow<MaterialTextureAutoBind>("材质贴图自动工具");
    }

    private void OnGUI()
    {
        GUILayout.Space(12);
        GUILayout.Label("URP材质+贴图自动创建绑定", EditorStyles.boldLabel);
        GUILayout.Space(12);

        // 1. 贴图根文件夹选择
        GUILayout.Label("贴图根文件夹（内含贴图子目录）：");
        _texRootFolder = EditorGUILayout.ObjectField(_texRootFolder, typeof(DefaultAsset), false);

        GUILayout.Space(8);

        // 2. 材质保存文件夹选择
        GUILayout.Label("材质保存文件夹：");
        _matSaveFolder = EditorGUILayout.ObjectField(_matSaveFolder, typeof(DefaultAsset), false);

        GUILayout.Space(20);

        // 3. 执行按钮
        GUI.backgroundColor = new Color(0.3f, 0.8f, 0.3f);
        if (GUILayout.Button("自动创建材质 + 绑定贴图", GUILayout.Height(40)))
        {
            ExecuteCreateAndBind();
        }
        GUI.backgroundColor = Color.white;

        GUILayout.Space(10);
        GUILayout.Label("规则：子文件夹名 → 材质名(xxx_MS) | 贴图按 _M_后缀 自动匹配", EditorStyles.miniLabel);
    }
    #endregion

    #region 核心执行逻辑
    private void ExecuteCreateAndBind()
    {
        // 校验文件夹有效性
        string texRootPath = AssetDatabase.GetAssetPath(_texRootFolder);
        string matSavePath = AssetDatabase.GetAssetPath(_matSaveFolder);

        if (!CheckFolderValid(texRootPath, "贴图根文件夹")) return;
        if (!CheckFolderValid(matSavePath, "材质保存文件夹")) return;

        // 获取贴图根目录下所有子文件夹
        string[] subFolders = AssetDatabase.GetSubFolders(texRootPath);
        if (subFolders == null || subFolders.Length == 0)
        {
            EditorUtility.DisplayDialog("提示", "贴图根目录下未找到任何子文件夹！", "确定");
            return;
        }

        int matCreateCount = 0;
        int texBindCount = 0;

        // 遍历每一个贴图子文件夹
        foreach (string subFolderPath in subFolders)
        {
            // 子文件夹名称 = 材质前缀
            string folderName = Path.GetFileName(subFolderPath);
            string matFileName = $"{folderName}_MS.mat";
            string matFullPath = Path.Combine(matSavePath, matFileName);

            // 1. 创建/读取材质
            Material targetMat = CreateOrLoadMaterial(matFullPath, folderName);
            if (targetMat == null) continue;

            matCreateCount++;

            // 2. 遍历当前子文件夹内所有贴图，自动绑定
            texBindCount += BindTextureToMaterial(subFolderPath, targetMat);
        }

        // 刷新资源数据库
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 结果弹窗
        string resultMsg = $"执行完成！\n创建/更新材质：{matCreateCount} 个\n成功绑定贴图：{texBindCount} 张";
        EditorUtility.DisplayDialog("执行结果", resultMsg, "确定");
        Debug.Log(resultMsg);
    }
    #endregion

    #region 工具方法：文件夹校验
    private bool CheckFolderValid(string assetPath, string folderName)
    {
        if (string.IsNullOrEmpty(assetPath) || !AssetDatabase.IsValidFolder(assetPath))
        {
            EditorUtility.DisplayDialog("路径错误", $"请选择有效的【{folderName}】！", "确定");
            return false;
        }
        return true;
    }
    #endregion

    #region 工具方法：创建/加载 URP Lit 材质
    private Material CreateOrLoadMaterial(string matPath, string folderName)
    {
        // 材质已存在，直接读取
        Material existMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (existMat != null)
        {
            Debug.Log($"材质已存在，复用：{folderName}_MS");
            return existMat;
        }

        // 查找 URP Lit Shader
        Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLitShader == null)
        {
            Debug.LogError($"未找到 Shader：Universal Render Pipeline/Lit，请检查URP管线配置！路径：{matPath}");
            return null;
        }

        // 新建材质并保存
        Material newMat = new Material(urpLitShader);
        AssetDatabase.CreateAsset(newMat, matPath);
        Debug.Log($"新建材质：{folderName}_MS");
        return newMat;
    }
    #endregion

    #region 工具方法：遍历贴图并绑定到材质
    private int BindTextureToMaterial(string texFolderPath, Material mat)
    {
        int bindCount = 0;
        // 获取文件夹内所有文件
        string[] allFiles = Directory.GetFiles(texFolderPath);

        foreach (string fileFullPath in allFiles)
        {
            // 过滤非贴图文件
            string fileExt = Path.GetExtension(fileFullPath).ToLower();
            bool isTexture = false;
            foreach (string ext in _texExtensions)
            {
                if (fileExt == ext)
                {
                    isTexture = true;
                    break;
                }
            }
            if (!isTexture) continue;

            // 转为Unity Asset路径
            string assetTexPath = FileUtil.GetProjectRelativePath(fileFullPath);
            Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(assetTexPath);
            if (tex == null)
            {
                Debug.LogWarning($"加载贴图失败：{assetTexPath}");
                continue;
            }

            // 解析贴图名称，提取类型关键词
            string fileNameNoExt = Path.GetFileNameWithoutExtension(fileFullPath).ToLower();
            if (!fileNameNoExt.Contains("_m_")) continue;

            // 截取 _M_ 后面的字符串作为匹配关键词
            string[] nameSplit = fileNameNoExt.Split(new[] { "_m_" }, System.StringSplitOptions.None);
            if (nameSplit.Length < 2) continue;

            string texTypeKey = nameSplit[1];
            string targetProp = string.Empty;

            // 匹配对应材质属性
            foreach (var kv in _texPropertyMap)
            {
                if (texTypeKey.Contains(kv.Key))
                {
                    targetProp = kv.Value;
                    break;
                }
            }

            if (string.IsNullOrEmpty(targetProp))
            {
                Debug.Log($"未识别贴图类型，跳过：{fileNameNoExt}");
                continue;
            }

            // 赋值贴图到材质
            mat.SetTexture(targetProp, tex);
            bindCount++;

            // ========== 特殊属性配置（根据贴图类型自动开启开关） ==========
            switch (targetProp)
            {
                case "_BumpMap":
                    mat.SetFloat("_BumpScale", 1f); // 开启法线强度
                    break;
                case "_MetallicGlossMap":
                    mat.SetFloat("_Metallic", 1f);  // 启用金属贴图
                    break;
                case "_EmissionMap":
                    mat.EnableKeyword("_EMISSION"); // 开启自发光
                    mat.SetColor("_EmissionColor", Color.white);
                    break;
            }

            Debug.Log($"绑定贴图成功：{fileNameNoExt} → 材质属性 {targetProp}");
        }

        return bindCount;
    }
    #endregion
}