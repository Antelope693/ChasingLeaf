using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static ChosTIS.Utilities;

namespace ChosTIS.SaveLoadSystem
{
    public class InventorySaveLoadService : Singleton<InventorySaveLoadService>, ISaveable
    {
        [Header("ItemDetails Data")]
        public ItemDataList_SO itemDataList_SO;
        [Header("TetrisItem Database")]
        public InventoryData_SO inventoryData_SO;
        [Header("Slot Panels")]
        public InventorySlot[] inventorySlots;
        [Header("PersistentGrid")]
        public TetrisItemGrid[] persistentGridArray;
        private Dictionary<int, TetrisItem> slotItemDic = new();
        private Dictionary<int, TetrisItem> parentItemDic = new();
        private Dictionary<int, TetrisItem> normalItemDic = new();

        public string GUID => GetComponent<DataGUID>().guid;

        private void OnEnable()
        {
            ChosTIS.Utility.EventHandler.InstantiateInventoryItemUI += HandleInstantiateUI;
            ChosTIS.Utility.EventHandler.DeleteObjectEvent += HandleDeleteItem;
        }

        private void OnDisable()
        {
            ChosTIS.Utility.EventHandler.InstantiateInventoryItemUI -= HandleInstantiateUI;
            ChosTIS.Utility.EventHandler.DeleteObjectEvent -= HandleDeleteItem;
        }

        private void Start()
        {
            ISaveable saveable = this;
            saveable.RegisterSaveable();
        }

        public GameSaveData GenerateSaveData()
        {
            GameSaveData saveData = new()
            {
                inventoryDict = new Dictionary<string, List<GridItem>>
                {
                    { inventoryData_SO.name, inventoryData_SO.inventoryItemList }
                },
                gameSaveTimeDict = new Dictionary<string, string>
                {
                    { "SaveTime", System.DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss") }
                }
            };

            return saveData;
        }

        public void RestoreData(GameSaveData saveData)
        {
            // 先保存新数据
            var newData = saveData.inventoryDict[inventoryData_SO.name];
            
            // 清理现有物品
            HandleDeleteItem();
            
            // 加载新数据
            inventoryData_SO.inventoryItemList = newData;
        }

        public void HandleInstantiateUI()
        {
            StartCoroutine(InstantiateInventoryItemUICoroutine());
        }

        /// <summary>
        /// Asynchronous generation of item UI during archive loading
        /// </summary>
        /// <returns></returns>
        public IEnumerator InstantiateInventoryItemUICoroutine()
        {
            var operations = new Action[] {
                UpdateSlotItem,
                UpdateParentItem,
                SetTetrisItemGrid,
                UpdateItem,
                UpdateIndex
            };

            foreach (var op in operations)
            {
                op();
                yield return null;
            }
        }

        private void UpdateSlotItem()
        {
            if (inventorySlots == null || inventorySlots.Length == 0)
            {
                Debug.LogError("[UpdateSlotItem] inventorySlots 数组为空或未初始化");
                return;
            }

            foreach (GridItem item in inventoryData_SO.inventoryItemList)
            {
                if (item.isOnSlot)
                {
                    try
                    {
                        ItemDetails itemDetails = itemDataList_SO.GetItemDetailsByID(item.itemID);
                        if (itemDetails == null)
                        {
                            Debug.LogError($"[UpdateSlotItem] 找不到物品ID: {item.itemID}");
                            continue;
                        }

                        InventorySlot targetSlot = GetSlotByType(itemDetails.inventorySlotType);
                        if (targetSlot == null)
                        {
                            Debug.LogError($"[UpdateSlotItem] 找不到对应类型的槽位: {itemDetails.inventorySlotType}");
                            continue;
                        }

                        // 为槽位创建一个临时的 TetrisItemGrid 组件
                        var tempGrid = targetSlot.gameObject.AddComponent<TetrisItemGrid>();
                        tempGrid.gridSizeWidth = 1;
                        tempGrid.gridSizeHeight = 1;

                        TetrisItem tetrisItem = Instantiate(itemDetails.uiPrefab).GetComponent<TetrisItem>();
                        if (tetrisItem == null)
                        {
                            Debug.LogError($"[UpdateSlotItem] 物品预制体没有TetrisItem组件: {itemDetails.itemName}");
                            Destroy(tempGrid);
                            continue;
                        }

                        slotItemDic.Add(item.itemIndex, tetrisItem);
                        tetrisItem.Rotated = RotationHelper.IsRotated(item.direction);
                        tetrisItem.Dir = item.direction;
                        tetrisItem.Initialize(itemDetails, null, tempGrid);
                        targetSlot.PlaceTetrisItem(tetrisItem);
                        tetrisItem.CurrentInventoryContainer = targetSlot;

                        // 初始化完成后移除临时组件
                        Destroy(tempGrid);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[UpdateSlotItem] 加载物品时出错: {e.Message}\n{e.StackTrace}");
                    }
                }
            }
        }

        private void UpdateParentItem()
        {
            foreach (GridItem item in inventoryData_SO.inventoryItemList)
            {
                if (item.isParent)
                {
                    TetrisItem tetrisItem = CreateItemByData(item);
                    parentItemDic.Add(item.itemIndex, tetrisItem);
                    if (item.parentItemIndex != 0)
                    {
                        slotItemDic.TryGetValue(item.parentItemIndex, out TetrisItem parentItem);
                        parentItem.TryGetItemComponent<GridPanelComponent>(out GridPanelComponent gridPanel);
                        TetrisItemGrid grid = gridPanel.GridPanel.transform.GetChild(item.gridPIndex).GetComponent<TetrisItemGrid>();
                        tetrisItem.Initialize(itemDataList_SO.GetItemDetailsByID(item.itemID), null, grid);
                        grid.PlaceTetrisItem(tetrisItem, tetrisItem.onGridPositionX, tetrisItem.onGridPositionY);
                    }
                    else
                    {
                        TetrisItemGrid tetrisItemGrid = persistentGridArray[--item.persistentGridTypeIndex];
                        tetrisItem.Initialize(itemDataList_SO.GetItemDetailsByID(item.itemID), null, tetrisItemGrid);
                        tetrisItemGrid.PlaceTetrisItem(tetrisItem, tetrisItem.onGridPositionX, tetrisItem.onGridPositionY);
                    }
                }
            }
        }

        private void SetTetrisItemGrid()
        {
            foreach (GridItem item in inventoryData_SO.inventoryItemList)
            {
                if (item.isParent)
                {
                    parentItemDic.TryGetValue(item.itemIndex, out TetrisItem parentItem);
                    parentItem.TryGetItemComponent<GridPanelComponent>(out GridPanelComponent gridPanel);
                    gridPanel.GridPanel.gameObject.SetActive(true);
                }
            }
        }

        private void UpdateItem()
        {
            foreach (GridItem item in inventoryData_SO.inventoryItemList)
            {
                if (!item.isOnSlot && !item.isParent)
                {
                    TetrisItem tetrisItem = CreateItemByData(item);
                    normalItemDic.Add(item.itemIndex, tetrisItem);
                    TetrisItem parentItem;
                    if (slotItemDic.TryGetValue(item.parentItemIndex, out parentItem))
                    {
                        parentItem.TryGetItemComponent<GridPanelComponent>(out GridPanelComponent gridPanel);
                        TetrisItemGrid grid = gridPanel.GridPanel.transform.GetChild(item.gridPIndex).GetComponent<TetrisItemGrid>();
                        tetrisItem.Initialize(itemDataList_SO.GetItemDetailsByID(item.itemID), item, grid);
                        grid.PlaceTetrisItem(tetrisItem, tetrisItem.onGridPositionX, tetrisItem.onGridPositionY);
                    }
                    else if (parentItemDic.TryGetValue(item.parentItemIndex, out parentItem))
                    {
                        parentItem.TryGetItemComponent<GridPanelComponent>(out GridPanelComponent gridPanel);
                        TetrisItemGrid grid = gridPanel.GridPanel.transform.GetChild(item.gridPIndex).GetComponent<TetrisItemGrid>();
                        tetrisItem.Initialize(itemDataList_SO.GetItemDetailsByID(item.itemID), item, grid);
                        grid.PlaceTetrisItem(tetrisItem, tetrisItem.onGridPositionX, tetrisItem.onGridPositionY);
                        gridPanel.GridPanel.gameObject.SetActive(false);
                    }
                    else
                    {
                        TetrisItemGrid tetrisItemGrid = persistentGridArray[--item.persistentGridTypeIndex];
                        tetrisItem.Initialize(itemDataList_SO.GetItemDetailsByID(item.itemID), item, tetrisItemGrid);
                        tetrisItemGrid.PlaceTetrisItem(tetrisItem, tetrisItem.onGridPositionX, tetrisItem.onGridPositionY);
                    }
                }
                if (item.isParent)
                {
                    if (parentItemDic.TryGetValue(item.itemIndex, out TetrisItem parentItem))
                    {
                        parentItem.TryGetItemComponent<GridPanelComponent>(out GridPanelComponent gridPanel);
                        gridPanel.GridPanel.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void UpdateIndex()
        {
            foreach (GridItem item in inventoryData_SO.inventoryItemList)
            {
                if (slotItemDic.TryGetValue(item.itemIndex, out TetrisItem slotItem))
                {
                    slotItem.SetItemData(item.itemIndex);
                    //Debug.Log("A");
                }
                else if (parentItemDic.TryGetValue(item.itemIndex, out TetrisItem parentItem))
                {
                    parentItem.SetItemData(item.itemIndex);
                    //Debug.Log("B");
                }
                else if (normalItemDic.TryGetValue(item.itemIndex, out TetrisItem normalItem))
                {
                    normalItem.SetItemData(item.itemIndex);
                    //Debug.Log("C");
                }
            }
        }

        private InventorySlot GetSlotByType(InventorySlotType type)
        {
            if (inventorySlots == null || inventorySlots.Length == 0)
            {
                Debug.LogError("[GetSlotByType] inventorySlots 数组为空或未初始化");
                return null;
            }

            foreach (InventorySlot slot in inventorySlots)
            {
                if (slot == null)
                {
                    Debug.LogWarning("[GetSlotByType] 发现空的槽位引用");
                    continue;
                }

                var slotComponent = slot.GetComponent<InventorySlot>();
                if (slotComponent == null)
                {
                    Debug.LogWarning($"[GetSlotByType] 槽位 {slot.name} 没有 InventorySlot 组件");
                    continue;
                }

                if (slotComponent.GetInventorySlotType() == type)
                {
                    return slot;
                }
            }

            Debug.LogError($"[GetSlotByType] 找不到类型为 {type} 的槽位");
            return null;
        }

        private void HandleDeleteItem()
        {
            // 清理所有字典
            slotItemDic.Clear();
            parentItemDic.Clear();
            normalItemDic.Clear();
            
            // 清理所有物品对象
            if (inventoryData_SO.inventoryItemList != null)
            {
                foreach (GridItem item in inventoryData_SO.inventoryItemList)
                {
                    if (item != null)
                    {
                        GameObject itemObj = InstanceIDManager.GetObject<TetrisItem>(item.itemIndex)?.gameObject;
                        if (itemObj != null)
                        {
                            Destroy(itemObj);
                        }
                    }
                }
            }
            
            // 最后清空列表
            inventoryData_SO.inventoryItemList.Clear();
        }

        private TetrisItem CreateItemByData(GridItem gridItem)
        {
            ItemDetails details = itemDataList_SO.GetItemDetailsByID(gridItem.itemID);
            TetrisItem item = Instantiate(details.uiPrefab).GetComponent<TetrisItem>();
            item.Rotated = RotationHelper.IsRotated(gridItem.direction);
            item.Dir = gridItem.direction;
            item.onGridPositionX = gridItem.orginPosition.x;
            item.onGridPositionY = gridItem.orginPosition.y;
            return item;
        }

    }
}