using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [FilePath("UserSettings/JamzeySt.Strew.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class StrewSettings : ScriptableSingleton<StrewSettings>
    {
        public GameObject ActivePrefab;
        public StrewPalette ActivePalette;

        public bool AlignToNormal;
        public StrewMountMode Mount = StrewMountMode.Auto;
        public StrewWallFacing WallFacing = StrewWallFacing.Front;
        public StrewRestOn RestOn = StrewRestOn.BoundsBottom;
        public float HeightOffset;
        public bool SnapToGrid;
        public float GridSize = 1f;
        public bool SnapRotation = true;
        public float RotationStep = 15f;
        public float Yaw;
        public bool RandomYaw;
        public float Scale = 1f;

        public StrewSurfaceSource Surface = StrewSurfaceSource.MeshesAndColliders;
        public int Layers = ~0;

        public float TileSize = 72f;

        public StrewBrushMode BrushMode = StrewBrushMode.Paint;
        public float BrushRadius = 5f;
        public float BrushDensity = 0.5f;
        public float BrushSpacing = 1f;
        public bool BrushAlignToNormal;
        public bool BrushRandomYaw = true;
        public float BrushScaleMin = 0.8f;
        public float BrushScaleMax = 1.2f;
        public bool BrushTint;
        public Color BrushTintA = Color.white;
        public Color BrushTintB = new Color(0.78f, 0.74f, 0.6f, 1f);
        public float BrushSlopeMin;
        public float BrushSlopeMax = 60f;
        public bool BrushUseHeight;
        public float BrushHeightMin = -100f;
        public float BrushHeightMax = 100f;
        public bool BrushLandOnStrewn;
        public bool BrushGroup = true;

        public StrewAlignTo ArrangeAlignTo = StrewAlignTo.Selection;
        public StrewDistributeMode ArrangeDistribute = StrewDistributeMode.Centers;
        public bool ArrangeFacePath = true;
        public bool ArrangeDropOnPath = true;
        public GameObject ReplacePrefab;
        public bool ReplaceKeepRotation = true;
        public bool ReplaceKeepScale = true;
        public bool ReplaceRestOnBottom;
        public bool ReplaceKeepName;

        public StrewReplaceOptions ToReplaceOptions() => new StrewReplaceOptions
        {
            KeepRotation = ReplaceKeepRotation,
            KeepScale = ReplaceKeepScale,
            RestOnOldBottom = ReplaceRestOnBottom,
            KeepName = ReplaceKeepName,
        };

        public StrewBrushOptions ToBrushOptions() => new StrewBrushOptions
        {
            Radius = BrushRadius,
            Density = BrushDensity,
            Spacing = BrushSpacing,
            AlignToNormal = BrushAlignToNormal,
            RandomYaw = BrushRandomYaw,
            ScaleMin = BrushScaleMin,
            ScaleMax = BrushScaleMax,
            Tint = BrushTint,
            TintA = BrushTintA,
            TintB = BrushTintB,
            SlopeMin = BrushSlopeMin,
            SlopeMax = BrushSlopeMax,
            UseHeight = BrushUseHeight,
            HeightMin = BrushHeightMin,
            HeightMax = BrushHeightMax,
            LandOnStrewn = BrushLandOnStrewn,
            Group = BrushGroup,
            RestOn = RestOn,
            Filter = ToFilter(),
            LayerMode = BrushLayerMode,
            Layers = new List<TerrainLayer>(BrushLayers),
            LayerThreshold = BrushLayerThreshold,
            LayersOnMeshes = BrushLayersOnMeshes,
        };

        public bool SceneNotifications = true;

        public void ResetToolSettings()
        {
            AlignToNormal = false; Mount = StrewMountMode.Auto; WallFacing = StrewWallFacing.Front; RestOn = StrewRestOn.BoundsBottom; HeightOffset = 0f;
            PhysicsDropHeight = 0f; PhysicsTumble = false; PhysicsMaxSeconds = 5f; BrushSettle = false;
            LineFromPath = false; LineUseCount = false; LineSpacing = 2f; LineCount = 10; LineSmooth = true; LineClosed = false; LinePick = StrewLinePick.Random;
            LineFaceAlong = true; LineAlign = false; LineGround = true; LineTurn = 0f; LineJitter = 0f; LineScaleMin = 1f; LineScaleMax = 1f;
            BrushLayerMode = StrewLayerMode.Any; BrushLayers.Clear(); BrushLayerThreshold = 0.5f; BrushLayersOnMeshes = true;
            SnapToGrid = false; GridSize = 1f; SnapRotation = true; RotationStep = 15f; Yaw = 0f; RandomYaw = false; Scale = 1f;
            Surface = StrewSurfaceSource.MeshesAndColliders; Layers = ~0; TileSize = 72f;
            BrushMode = StrewBrushMode.Paint; BrushRadius = 5f; BrushDensity = 0.5f; BrushSpacing = 1f;
            BrushAlignToNormal = false; BrushRandomYaw = true; BrushScaleMin = 0.8f; BrushScaleMax = 1.2f;
            BrushTint = false; BrushTintA = Color.white; BrushTintB = new Color(0.78f, 0.74f, 0.6f, 1f);
            BrushSlopeMin = 0f; BrushSlopeMax = 60f; BrushUseHeight = false; BrushHeightMin = -100f; BrushHeightMax = 100f;
            BrushLandOnStrewn = false; BrushGroup = true;
            ArrangeAlignTo = StrewAlignTo.Selection; ArrangeDistribute = StrewDistributeMode.Centers; ArrangeFacePath = true; ArrangeDropOnPath = true;
            ReplaceKeepRotation = true; ReplaceKeepScale = true; ReplaceRestOnBottom = false; ReplaceKeepName = false;
            SceneNotifications = true;
            ActivePreset = null;
            Commit();
        }

        public string ActiveGroup = "";
        public StrewBrushPreset ActivePreset;

        public string EffectiveGroup => ActivePalette != null && ActivePalette.HasGroup(ActiveGroup) ? ActiveGroup : "";

        public List<StrewChoice> Choices() => StrewBrush.ChoicesFrom(ActivePalette, ActivePrefab, EffectiveGroup);

        public string GroupName
        {
            get
            {
                if (ActivePalette == null) return ActivePrefab != null ? ActivePrefab.name : "Objects";
                string g = EffectiveGroup;
                return g.Length > 0 ? ActivePalette.name + " · " + g : ActivePalette.name;
            }
        }

        public void Commit() => Save(true);

        public StrewPlaceOptions ToOptions() => new StrewPlaceOptions
        {
            AlignToNormal = AlignToNormal,
            RestOn = RestOn,
            HeightOffset = HeightOffset,
            Yaw = Yaw,
            SnapRotation = SnapRotation,
            RotationStep = RotationStep,
            Scale = Scale,
            Mount = Mount,
            Facing = WallFacing,
        };

        public bool LineFromPath;
        public bool LineUseCount;
        public float LineSpacing = 2f;
        public int LineCount = 10;
        public bool LineSmooth = true;
        public bool LineClosed;
        public StrewLinePick LinePick = StrewLinePick.Random;
        public bool LineFaceAlong = true;
        public bool LineAlign;
        public bool LineGround = true;
        public float LineTurn;
        public float LineJitter;
        public float LineScaleMin = 1f;
        public float LineScaleMax = 1f;

        public StrewLayerMode BrushLayerMode = StrewLayerMode.Any;
        public List<TerrainLayer> BrushLayers = new List<TerrainLayer>();
        public float BrushLayerThreshold = 0.5f;
        public bool BrushLayersOnMeshes = true;

        public StrewLineOptions ToLineOptions() => new StrewLineOptions
        {
            UseCount = LineUseCount,
            Spacing = LineSpacing,
            Count = LineCount,
            Smooth = LineSmooth,
            Closed = LineClosed,
            Pick = LinePick,
            FaceAlong = LineFaceAlong,
            AlignToSurface = LineAlign,
            Ground = LineGround,
            Turn = LineTurn,
            YawJitter = LineJitter,
            ScaleMin = LineScaleMin,
            ScaleMax = LineScaleMax,
            RestOn = RestOn,
            Group = BrushGroup,
            Filter = ToFilter(),
        };

        public float PhysicsDropHeight;
        public bool PhysicsTumble;
        public float PhysicsMaxSeconds = 5f;
        public bool BrushSettle;
        public bool StampAddToPalette = true;
        public bool ThemeCustom;
        public Color ThemeBackground = new Color(0x26 / 255f, 0x26 / 255f, 0x24 / 255f, 1f);
        public Color ThemePanels = new Color(0x30 / 255f, 0x30 / 255f, 0x2E / 255f, 1f);
        public Color ThemeAccent = new Color(0xD9 / 255f, 0x77 / 255f, 0x57 / 255f, 1f);
        public bool SocketSnap = true;
        public bool SocketAuto;
        public float SocketRadius = 1f;

        public StrewArrayShape ArrayShape = StrewArrayShape.Grid;
        public int ArrayCountX = 3, ArrayCountY = 1, ArrayCountZ = 3;
        public bool ArrayBySize = true;
        public Vector3 ArrayGap = new Vector3(0.5f, 0f, 0.5f);
        public Vector3 ArraySpacing = new Vector3(2f, 2f, 2f);
        public bool ArrayLocal = true;
        public bool ArrayCentered;
        public int ArrayRingCount = 8;
        public float ArrayRingRadius = 3f;
        public float ArrayRingArc = 360f;
        public bool ArrayFaceCenter = true;
        public int ArrayChainCount = 5;
        public int ArrayChainFrom = -1;
        public float ArrayChainBend;
        public bool ArrayGround;
        public float ArraySkip;
        public float ArrayJitter;
        public float ArrayYawJitter;
        public float ArrayScaleMin = 1f, ArrayScaleMax = 1f;
        public bool ArrayGroup = true;

        public StrewArrayOptions ToArrayOptions() => new StrewArrayOptions
        {
            Shape = ArrayShape,
            CountX = ArrayCountX, CountY = ArrayCountY, CountZ = ArrayCountZ,
            BySize = ArrayBySize, Gap = ArrayGap, Spacing = ArraySpacing,
            LocalAxes = ArrayLocal, Centered = ArrayCentered,
            RingCount = ArrayRingCount, RingRadius = ArrayRingRadius, RingArc = ArrayRingArc, RingFaceCenter = ArrayFaceCenter,
            ChainCount = ArrayChainCount, ChainFrom = ArrayChainFrom, ChainBend = ArrayChainBend,
            Ground = ArrayGround, Skip = ArraySkip, Jitter = ArrayJitter, YawJitter = ArrayYawJitter,
            ScaleMin = ArrayScaleMin, ScaleMax = ArrayScaleMax, Group = ArrayGroup,
            AutoSockets = true,
            Filter = ToFilter(),
        };

        public StrewPhysicsDropOptions ToPhysicsOptions(int seed) => new StrewPhysicsDropOptions
        {
            DropHeight = PhysicsDropHeight,
            Tumble = PhysicsTumble,
            MaxSeconds = PhysicsMaxSeconds,
            Seed = seed,
        };

        public StrewCastFilter ToFilter(ICollection<GameObject> ignore = null) => new StrewCastFilter
        {
            Layers = Layers,
            Source = Surface,
            Ignore = ignore,
            SkipHidden = true,
        };
    }
}
