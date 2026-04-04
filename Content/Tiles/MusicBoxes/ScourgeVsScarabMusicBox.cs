using CalamityFables.Content.Boss.DesertWormBoss;
using CalamityFables.Content.Items.BurntDesert;
using CalamityFables.Content.Items.Wulfrum;
using CalamityFables.Content.NPCs.Wulfrum;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.ObjectInteractions;
using Terraria.Localization;
using Terraria.ObjectData;
using Terraria.Utilities;

namespace CalamityFables.Content.Tiles.MusicBox
{
    public class ScourgeVsScarabMusicBoxItem : ModItem
    {
        public override string Texture => AssetDirectory.MusicBoxes + Name;
        public override bool IsLoadingEnabled(Mod mod) => ScourgeVsScarab.HasCorrectSpiritVersion;
        public static int MusicSlot;

        public override void SetStaticDefaults()
        {
            ItemID.Sets.CanGetPrefixes[Type] = false;
            ItemID.Sets.ShimmerTransformToItem[Type] = ItemID.MusicBox;
            MusicSlot = MusicLoader.GetMusicSlot(CalamityFables.Instance, "Sounds/Music/ScourgeVsScarab");
            MusicLoader.AddMusicBox(Mod, MusicSlot, Type, ModContent.TileType<ScourgeVsScarabMusicBox>());
            FablesGeneralSystemHooks.PreventMusicBoxAutoPlayMusic(ModContent.TileType<ScourgeVsScarabMusicBox>());
        }

        public override void SetDefaults()
        {
            Item.DefaultToMusicBox(ModContent.TileType<ScourgeVsScarabMusicBox>(), 0);
        }
    }

    public class ScourgeVsScarabMusicBox : ModTile, ICustomLayerTile
    {
        public override bool IsLoadingEnabled(Mod mod) => ScourgeVsScarab.HasCorrectSpiritVersion;

        public override string Texture => AssetDirectory.MusicBoxes + Name;

        public override void SetStaticDefaults()
        {
            DustType = DustID.Gold;
            Main.tileFrameImportant[Type] = true;
            Main.tileObsidianKill[Type] = true;
            TileID.Sets.HasOutlines[Type] = true;
            TileID.Sets.DisableSmartCursor[Type] = true;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x2);
            TileObjectData.newTile.Origin = new Point16(1, 1);
            TileObjectData.newTile.LavaDeath = false;
            TileObjectData.newTile.DrawYOffset = 2;
            TileObjectData.newTile.StyleLineSkip = 6;
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(182, 160, 102), Language.GetText("ItemName.MusicBox"));

            FablesGeneralSystemHooks.SwitchMusicBox.Add(Type, CustomToggle);

            RegisterItemDrop(ModContent.ItemType<ScourgeVsScarabMusicBoxItem>());
        }

        //Custom toggle cuz our music box is 3 wide
        private bool CustomToggle(int i, int j)
        {
            Tile t = Main.tile[i, j];
            if (t.TileType != Type)
                return false;

            int left = i - ((t.TileFrameX / 18) % 3);
            int top = j - t.TileFrameY / 18;

            //Offset all tiles 
            int frameOffset = t.TileFrameX >= 54 ? -1 : 1;
            for (int x = left; x < left + 3; x++)
                for (int y = top; y < top + 2; y++)
                {
                    Tile transformTile = Main.tile[x, y];
                    transformTile.TileFrameX = (short)(transformTile.TileFrameX + frameOffset * 54);
                    if (Wiring.running)
                        Wiring.SkipWire(x, y);
                }

            return true;
        }

        public override void MouseOver(int i, int j)
        {
            Player player = Main.LocalPlayer;
            player.noThrow = 2;
            player.cursorItemIconEnabled = true;
            player.cursorItemIconID = ModContent.ItemType<ScourgeVsScarabMusicBoxItem>();
        }

        public override void NearbyEffects(int i, int j, bool closer)
        {
            if (Main.tile[i, j].TileFrameX == 72)
                Main.SceneMetrics.ActiveMusicBox = ScourgeVsScarabMusicBoxItem.MusicSlot;
        }

        public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings)
        {
            return true;
        }

        public override void DrawEffects(int i, int j, SpriteBatch spriteBatch, ref TileDrawInfo drawData)
        {
            Tile t = Main.tile[i, j];
            if (drawData.tileFrameX == 72 && drawData.tileFrameY == 0)
            {
                ExtraTileRenderLayers.AddSpecialDrawingPoint(i, j, TileDrawLayer.PostDrawTiles, true);
                FablesUtils.MusicBoxParticles(i, j);
            }
        }

        public void DrawSpecialLayer(int i, int j, TileDrawLayer layer, SpriteBatch spriteBatch)
        {
            // Take the tile, check if it actually exists
            Point p = new Point(i, j);
            Tile t = Main.tile[p.X, p.Y];

            if (!TileDrawing.IsVisible(t))
                return;
            Color color = Color.White;
            // Get the initial draw parameters
            Texture2D texture = TextureAssets.Tile[Type].Value;
            if (t.TileColor != PaintID.None)
            {
                Texture2D paintedTex = Main.instance.TilePaintSystem.TryGetTileAndRequestIfNotReady(Type, 0, t.TileColor);
                texture = paintedTex ?? texture;
            }

            Rectangle frame = new Rectangle(116, 0, 36, 36);

            int left = i * 16;
            int top = j * 16;
            Vector2 drawPos = new Vector2(left - 10, top + 2);

            Effect effect = ScourgeVsScarab.GetElectrificationShader(texture, frame, i, 1f, ElectricDyeArmorShaderData.ZapTime[5] > 0 ? 1 : 0);

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, effect, Main.Transform);

            // Draw the main texture
            spriteBatch.Draw(texture, drawPos - Main.screenPosition, frame, color, 0f, Vector2.Zero, 1f, 0, 0);

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        }
    }
}