using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static ChosTIS.Utilities;

namespace ChosTIS
{
    public class TetrisItemGrid : MonoBehaviour, IInventoryContainer, IPointerEnterHandler, IPointerExitHandler
    {
        private TetrisItem[,] itemSlot;
        public TetrisItem RelatedTetrisItem { get; set; }
        public Dictionary<int, TetrisItem> OwnerItemDic { get; set; } = new();

        [Header("Grid Unit Size")]
        public GridConfigSO gridConfig;
        public float TileSizeWidth => gridConfig != null ? gridConfig.tileSizeWidth : 20f;
        public float TileSizeHeight => gridConfig != null ? gridConfig.tileSizeHeight : 20f;
        [Header("Grid Size")]
        public int gridSizeWidth = 1;
        public int gridSizeHeight = 1;
        [Header("Component")]
        [SerializeField] private RectTransform rectTransform;
        [SerializeField] private Canvas canvas;
        [SerializeField] private InventoryManager inventoryManager;

        // Calculate the position in the Grid panel
        private Vector2 positionOnTheGrid = new Vector2();
        // Calculate the coordinates in the Grid panel
        private Vector2Int tileGridPosition = new Vector2Int();

        private void Awake()
        {
            // 强制初始化itemSlot，防止未激活或未走Start的grid出错
            if (itemSlot == null && gridSizeWidth > 0 && gridSizeHeight > 0)
            {
                itemSlot = new TetrisItem[gridSizeWidth, gridSizeHeight];
            }
        }

        private void Start()
        {
            InstanceIDManager.Register(this);

            rectTransform = GetComponent<RectTransform>();
            canvas = FindObjectOfType<Canvas>();
            inventoryManager = FindObjectOfType<InventoryManager>();

            Initialize(gridSizeWidth, gridSizeHeight);
        }

        private void OnDestroy()
        {
            InstanceIDManager.Unregister(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            inventoryManager.selectedTetrisItemGrid = this;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            inventoryManager.selectedTetrisItemGrid = null;
        }

        //Resize Rect
        private void Initialize(int width, int height)
        {
            Vector2 size = new Vector2(width * TileSizeWidth, height * TileSizeHeight);
            rectTransform.sizeDelta = size;
        }

        /// <summary>
        /// Add items at grid coordinates
        /// </summary>
        /// <param name="item"></param>
        /// <param name="posX"></param>
        /// <param name="posY"></param>
        /// <param name="overlapItem"></param>
        /// <returns></returns>
        public bool TryPlaceTetrisItem(TetrisItem item, int posX, int posY)
        {
            if (BoundryCheck(posX, posY, item.WIDTH, item.HEIGHT) == false) return false;
            if (ValidPosCheck(item, posX, posY) == false) return false;
            PlaceTetrisItem(item, posX, posY);

            return true;
        }

        public bool TryPlaceTetrisItem(ref TetrisItem item, int posX, int posY, ref TetrisItem overlapItem)
        {
            //Determine if the item is out of bounds
            if (BoundryCheck(posX, posY, item.WIDTH, item.HEIGHT) == false) return false;
            //Check for overlapping items in the specified location and range. Multiple overlapping items have exited
            if (OverlapCheck(item, posX, posY, ref overlapItem) == false) return false;
            if (overlapItem != null
                && overlapItem.ItemDetails.itemID == item.ItemDetails.itemID
                && item.ItemDetails.maxStack != 0)
            {
                //Debug.Log($"Stack {item.name} to {overlapItem.name}");
                return PlaceOnOverlapItem(item, overlapItem);
            }
            if (ValidPosCheck(item, posX, posY) == false) return false;
            PlaceTetrisItem(item, posX, posY);
            if (item != null)
            {
                item.SetItemData(item.GetInstanceID());
                item.CurrentInventoryContainer = this;
                item.GetComponent<Image>().raycastTarget = true;
                item = null;
            }
            return true;
        }

        public bool PlaceOnOverlapItem(TetrisItem item, TetrisItem overlapltem)
        {
            if (Utilities.TetrisItemUtilities.TryStackItems(overlapltem, item))
            {
                item.SetItemData(item.GetInstanceID());
                overlapltem.SetItemData(overlapltem.GetInstanceID());
                item.TryGetItemComponent<StackableComponent>(out StackableComponent stackableComponent);
                if (stackableComponent.CurrentStack <= 0)
                {
                    TetrisItemGrid otherGrid = (TetrisItemGrid)item.CurrentInventoryContainer;
                    otherGrid.RemoveTetrisItem(item,
                    item.onGridPositionX,
                    item.onGridPositionY,
                    item.RotationOffset,
                    item.TetrisPieceShapePos);
                    item.RemoveItemData(item.GetInstanceID());
                    Destroy(item.gameObject);
                    Utilities.TetrisItemUtilities.TriggerPointerEnter(overlapltem.gameObject);
                }
                return true;
            }

            else
                return false;
        }

        //Add items according to grid coordinates
        public void PlaceTetrisItem(TetrisItem item, int posX, int posY)
        {
            item.transform.SetParent(transform, false);
            if (item.WIDTH == item.HEIGHT)
            {
                item.GetComponent<RectTransform>().sizeDelta = new Vector2(
                    item.WIDTH * TileSizeWidth, item.HEIGHT * TileSizeHeight);
            }
            List<Vector2Int> tetrisPieceShapePos = item.TetrisPieceShapePos;

            item.transform.rotation = Quaternion.Euler(0, 0, -RotationHelper.GetRotationAngle(item.Dir));

            //Occupy the corresponding size of the grid according to the size of the item
            foreach (Vector2Int v2i in tetrisPieceShapePos)
            {
                itemSlot[posX + v2i.x + item.RotationOffset.x, posY + v2i.y + item.RotationOffset.y] = item;
            }

            item.onGridPositionX = posX;
            item.onGridPositionY = posY;
            item.transform.localPosition = CalculatePositionOnGrid(item, posX, posY);
            if (!OwnerItemDic.ContainsKey(item.GetInstanceID()))
            {
                OwnerItemDic.Add(item.GetInstanceID(), item);
                Debug.Log($"[调试] Add {item.ItemDetails.itemName} to {name}, OwnerItemDic.Count={OwnerItemDic.Count}");
            }
        }

        //Get items by grid coordinates
        public TetrisItem RemoveTetrisItem(TetrisItem toReturn, int x, int y, Vector2Int oldRotationOffset, List<Vector2Int> tetrisPieceShapePositions)
        {
            if (toReturn == null) return null;
            CleanGridReference(x, y, oldRotationOffset, tetrisPieceShapePositions);
            if (OwnerItemDic.ContainsKey(toReturn.GetInstanceID()))
            {
                OwnerItemDic.Remove(toReturn.GetInstanceID());
                //Debug.Log($"Remove {toReturn.name} from {name}");
            }
            return toReturn;
        }

        //Unoccupy the corresponding size of the grid by item size
        private void CleanGridReference(int startColumn, int startRow, Vector2Int oldRotationOffset, List<Vector2Int> tetrisItemGrids)
        {
            //Check starting coordinates and item dimensions for out-of-bounds
            if (startRow < 0 || startRow >= gridSizeHeight ||
                startColumn < 0 || startColumn >= gridSizeWidth)
            {
                Debug.LogError($"Starting coordinates ({startRow}, {startColumn}) invalid");
                return;
            }

            foreach (Vector2Int v2i in tetrisItemGrids)
            {
                itemSlot[startColumn + v2i.x + oldRotationOffset.x, startRow + v2i.y + oldRotationOffset.y] = null;
            }
        }

        //Checks for overlapping items in the specified location and range and returns overlapItem and false if there are multiple overlapping items
        public bool OverlapCheck(TetrisItem item, int posX, int posY, ref TetrisItem overlapItem)
        {
            foreach (Vector2Int v2i in item.TetrisPieceShapePos)
            {
                //If there are items in the current location
                if (itemSlot[posX + v2i.x + item.RotationOffset.x, posY + v2i.y + item.RotationOffset.y] != null)
                {
                    //If the overlapItem has not yet been assigned a value (the first time an overlapping item is found)
                    if (overlapItem == null)
                    {
                        overlapItem = itemSlot[posX + v2i.x + item.RotationOffset.x, posY + v2i.y + item.RotationOffset.y];
                    }
                    else
                    {
                        //If you find multiple overlapping items in the range
                        if (overlapItem != itemSlot[posX + v2i.x + item.RotationOffset.x, posY + v2i.y + item.RotationOffset.y])
                        {
                            overlapItem = null;
                            return false;
                        }
                    }
                }
            }

            //Return true if all the locations being checked have the same overlapping items
            return true;
        }

        private bool ValidPosCheck(TetrisItem item, int posX, int posY)
        {
            if (item == null)
            {
                Debug.LogError($"[ValidPosCheck] item为null");
                return false;
            }
            if (item.TetrisPieceShapePos == null)
            {
                Debug.LogError($"[ValidPosCheck] item.TetrisPieceShapePos为null, item={item.name}");
                return false;
            }
            if (item.RotationOffset == null)
            {
                Debug.LogError($"[ValidPosCheck] item.RotationOffset为null, item={item.name}");
                return false;
            }
            if (itemSlot == null)
            {
                Debug.LogError($"[ValidPosCheck] itemSlot为null, grid={name}");
                return false;
            }
            foreach (Vector2Int v2i in item.TetrisPieceShapePos)
            {
                int checkX = posX + v2i.x + item.RotationOffset.x;
                int checkY = posY + v2i.y + item.RotationOffset.y;
                if (checkX < 0 || checkX >= gridSizeWidth || checkY < 0 || checkY >= gridSizeHeight)
                {
                    Debug.LogError($"[ValidPosCheck] 检查坐标越界: ({checkX},{checkY}) gridSize=({gridSizeWidth},{gridSizeHeight}) item={item.name}");
                    return false;
                }
                if (itemSlot[checkX, checkY] != null)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        ///Calculate the coordinates of position in the current grid
        /// </summary>
        /// <param name="position"></param>
        /// <returns></returns>
        public Vector2Int GetTileGridPosition(Vector2 position)
        {
            //Calculates the offset of the mouse position with respect to the RectTransform
            positionOnTheGrid.x = position.x - rectTransform.position.x;
            positionOnTheGrid.y = rectTransform.position.y - position.y;

            //Converts the offset to the grid position
            tileGridPosition.x = (int)(positionOnTheGrid.x / TileSizeWidth / canvas.scaleFactor);
            tileGridPosition.y = (int)(positionOnTheGrid.y / TileSizeHeight / canvas.scaleFactor);

            return tileGridPosition;
        }

        /// <summary>
        /// Determine if the item is out of bounds
        /// </summary>
        /// <param name="posX"></param>
        /// <param name="posY"></param>
        /// <param name="width"></param>
        /// <param name="height"></param>
        /// <returns></returns>
        public bool BoundryCheck(int posX, int posY, int width, int height)
        {
            if (PositionCheck(posX, posY) == false) return false;//Top left corner
            posX += width - 1;
            posY += height - 1;
            if (PositionCheck(posX, posY) == false) return false;//Lower right corner
            return true;
        }

        //Determine whether the grid coordinates are out of line
        bool PositionCheck(int posX, int posY)
        {
            if (posX < 0 || posY < 0) return false;
            if (posX >= gridSizeWidth || posY >= gridSizeHeight) return false;
            return true;
        }

        public Vector2 CalculateHighlighterPosition(int gridX, int gridY)
        {
            return new Vector2(
                gridX * TileSizeWidth,
                -gridY * TileSizeHeight
            );
        }
        public Vector2 CalculateTilePosition(TetrisItemGhost ghost, int gridX, int gridY)
        {
            return new Vector2(
                gridX * TileSizeWidth + ghost.RotationOffset.x * TileSizeWidth,
                -gridY * TileSizeHeight - ghost.RotationOffset.y * TileSizeHeight
            );
        }

        /// <summary>
        /// The grid coordinates are calculated as the UI pivot position
        /// </summary>
        /// <param name="item"></param>
        /// <param name="posX"></param>
        /// <param name="posY"></param>
        /// <returns></returns>
        public Vector2 CalculatePositionOnGrid(TetrisItem item, int posX, int posY)
        {
            return new Vector2(
                posX * TileSizeWidth + TileSizeWidth * item.WIDTH / 2,
                -(posY * TileSizeHeight + TileSizeHeight * item.HEIGHT / 2)
            );
        }

        //Get items by grid coordinates
        public TetrisItem GetTetrisItem(int x, int y)
        {
            return itemSlot[x, y];
        }

        public bool HasItem(int x, int y)
        {
            if (itemSlot[x, y] == null) return false;
            return true;
        }

        public PersistentGridIdentification GetPersistentGridIdentification()
        {
            return transform.GetComponent<PersistentGridIdentification>();
        }

        // 清空所有物品和格子占用
        public void ClearAllItems()
        {
            for (int x = 0; x < gridSizeWidth; x++)
                for (int y = 0; y < gridSizeHeight; y++)
                    itemSlot[x, y] = null;
            OwnerItemDic.Clear();
        }
    }
}