"""小人物品锁静态校验：核心/补丁文件、设置持久化与面板入口、关键补丁点与误伤保护。"""
from pathlib import Path

from validate_mod import fail, require_files

ROOT = Path(__file__).resolve().parents[2]
CORE_CS = ROOT / "Source/MyModeTest/ItemLock/ItemLockCore.cs"
PATCH_CS = ROOT / "Source/MyModeTest/ItemLock/ItemLockPatches.cs"
SETTINGS_CS = ROOT / "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = ROOT / "Source/MyModeTest/Core/MyModeTestMod.cs"
AGENTS_MD = ROOT / "AGENTS.md"


def _read(p: Path) -> str:
    if not p.is_file():
        fail(f"缺少文件：{p.relative_to(ROOT)}")
    return p.read_text(encoding="utf-8")


def validate_item_lock() -> None:
    require_files([CORE_CS, PATCH_CS, SETTINGS_CS, MOD_CS])
    core = _read(CORE_CS)
    patch = _read(PATCH_CS)
    settings = _read(SETTINGS_CS)
    mod = _read(MOD_CS)

    for needle in (
        "class MMTItemLockGameComponent : GameComponent",
        'Scribe_Collections.Look(ref lockedThings, "lockedThings", LookMode.Reference)',
        "public MMTItemLockGameComponent(Game game)",
        "WouldReplaceLockedApparel",
        "BlocksTransfer",
        "IsGearContainerOwner",
    ):
        if needle not in core:
            fail(f"ItemLockCore 缺少 {needle}")

    for needle in (
        'get_FirstUnloadableThing',
        "nameof(ThingOwner.TryDrop)",
        "nameof(ThingOwner.TryTransferToContainer)",
        "nameof(Pawn_CarryTracker.TryStartCarry)",
        "nameof(Pawn_EquipmentTracker.TryDropEquipment)",
        "nameof(Pawn_EquipmentTracker.TryTransferEquipmentToContainer)",
        "nameof(JobDriver_Equip.TryMakePreToilReservations)",
        "nameof(JobDriver_Wear.TryMakePreToilReservations)",
        "nameof(JobDriver_ForceTargetWear.TryMakePreToilReservations)",
        '"DoTransfer"',
        "nameof(Pawn_ApparelTracker.TryMoveToInventory)",
        "nameof(CaravanInventoryUtility.MoveAllApparelToSomeonesInventory)",
        "nameof(CaravanInventoryUtility.MoveAllEquipmentToSomeonesInventory)",
        "nameof(Pawn.AnythingToStrip)",
        "nameof(TransferableUtility.Transfer)",
        '"DrawThingRow"',
        '"InterfaceDrop"',
        "nameof(Pawn.GetGizmos)",
    ):
        if needle not in patch:
            fail(f"ItemLockPatches 缺少补丁点 {needle}")

    # 不得全局拦 Remove/SplitOff：强化台、充能台、进食用药均依赖它们正常取放/消耗
    for forbidden in (
        'nameof(ThingOwner.Remove)',
        'nameof(ThingOwner.SplitOff)',
        'nameof(Thing.SplitOff)',
        'nameof(Pawn_ApparelTracker.Remove)',
    ):
        if forbidden in patch:
            fail(f"物品锁禁止拦截底层消耗/强化共用方法：{forbidden}")

    for field in ("itemLockEnabled", "itemLockGizmoEnabled"):
        if f"public bool {field} = true;" not in settings:
            fail(f"MMTSettings 缺少默认开启字段 {field}")
        if f'Scribe_Values.Look(ref {field}, "{field}", true);' not in settings:
            fail(f"MMTSettings 缺少序列化 {field}")
        if f"{field} = true;" not in settings:
            fail(f"MMTSettings.ResetToDefaults 缺少重置 {field}")
        if f"ref s.{field}" not in mod:
            fail(f"MyModeTestMod 设置面板缺少 {field} 勾选框")

    for prop in ("ItemLockEnabled", "ItemLockGizmoEnabled"):
        if f"MMTSettings.{prop}" not in core and f"MMTSettings.{prop}" not in patch:
            fail(f"物品锁代码未读取设置属性 {prop}")

    compat_cs = ROOT / "Source/MyModeTest/ItemLock/NiceInventoryTabItemLockCompat.cs"
    compat = _read(compat_cs)
    for needle in (
        "NiceInventoryTab.ApparelGridSlot",
        "NiceInventoryTab.CommandUtility",
        "NiceInventoryTab.JobDriver_RemoveApparelToInventory",
        "CommandEquipWeaponPrefix",
        "CommandMoveWeaponPrefix",
        "CommandRemoveToInventoryPrefix",
        "RemoveToInventoryJobBlockPrefix",
        "MMTItemLock.Toggle",
    ):
        if needle not in compat:
            fail(f"NIT 物品锁兼容桥缺少 {needle}")
    if "NiceInventoryTabItemLockCompat.TryPatch(harmony);" not in mod:
        fail("MyModeTestMod 未注册 NiceInventoryTabItemLockCompat.TryPatch")

    agents = _read(AGENTS_MD)
    if "`ItemLock/`" not in agents or "`item_lock`" not in agents:
        fail("AGENTS.md 未登记 ItemLock/ 与 item_lock 校验套件")

    print("item_lock: OK")


SUITES = {"item_lock": validate_item_lock}
