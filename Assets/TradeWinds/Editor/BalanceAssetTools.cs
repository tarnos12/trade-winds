using TradeWinds.Game;
using UnityEditor;
using UnityEngine;

namespace TradeWinds.EditorTools
{
    /// <summary>Keeps Balance.asset in step with the Balance class: re-saving drops keys the code no longer has and
    /// writes new ones with their code defaults. Values of existing keys are never changed.</summary>
    public static class BalanceAssetTools
    {
        [MenuItem("Trade Winds/Resave Balance Asset")]
        public static void Resave()
        {
            var asset = AssetDatabase.LoadAssetAtPath<BalanceAsset>(GameSceneBuilder.BalancePath);
            if (asset == null)
            {
                Debug.LogError($"[TradeWinds] No Balance asset at {GameSceneBuilder.BalancePath}.");
                return;
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[TradeWinds] Balance asset re-saved.");
        }
    }
}
