using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ChosTIS;
using System.Collections.Generic;

public class GridSizeEditor : EditorWindow
{
    private float newWidth = 20f;
    private float newHeight = 20f;
    private Vector2 scrollPosition;

    [MenuItem("工具/背包系统/格子大小设置")]
    public static void ShowWindow()
    {
        GetWindow<GridSizeEditor>("格子大小设置");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("全局格子大小设置", EditorStyles.boldLabel);
        
        EditorGUILayout.Space(5);
        newWidth = EditorGUILayout.FloatField("格子宽度", newWidth);
        newHeight = EditorGUILayout.FloatField("格子高度", newHeight);

        EditorGUILayout.Space(10);
        if (GUILayout.Button("应用到所有网格容器"))
        {
            ApplyToAllGrids();
        }

        EditorGUILayout.Space(5);
        if (GUILayout.Button("重置所有为默认大小 (20x20)"))
        {
            newWidth = 20f;
            newHeight = 20f;
            ApplyToAllGrids();
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("当前场景中的网格容器:", EditorStyles.boldLabel);
        
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        var grids = FindAllGrids();
        foreach (var grid in grids)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.ObjectField(grid, typeof(TetrisItemGrid), true);
            EditorGUILayout.LabelField($"当前大小: {grid.tileSizeWidth}x{grid.tileSizeHeight}");
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void ApplyToAllGrids()
    {
        // 获取所有网格容器
        var grids = FindAllGrids();
        
        // 记录撤销
        Undo.RecordObjects(grids.ToArray(), "修改格子大小");

        foreach (var grid in grids)
        {
            // 设置每个实例的格子大小
            grid.tileSizeWidth = newWidth;
            grid.tileSizeHeight = newHeight;
            Vector2 size = new Vector2(grid.gridSizeWidth * newWidth, grid.gridSizeHeight * newHeight);
            grid.GetComponent<RectTransform>().sizeDelta = size;

            // 更新所有物品大小和位置
            foreach (var item in grid.OwnerItemDic.Values)
            {
                item.UpdateItemSize();
                item.transform.localPosition = grid.CalculatePositionOnGrid(item, item.onGridPositionX, item.onGridPositionY);
            }

            // 标记为已修改
            EditorUtility.SetDirty(grid);
        }

        // 标记场景已修改
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        
        // 显示完成提示
        EditorUtility.DisplayDialog("完成", "已成功更新所有网格容器的格子大小！", "确定");
    }

    private List<TetrisItemGrid> FindAllGrids()
    {
        return new List<TetrisItemGrid>(FindObjectsOfType<TetrisItemGrid>());
    }
} 