# Mana Odyssey 全部法术目录（按亲和树分层）

> 生成物：由 `tools/build_mo_spells_doc.py` 从 MO 只读源导出，勿手改，改脚本重跑。

> 数据源：`D:/SteamLibrary/steamapps/workshop/content/294100/3846855664`
> 中文翻译：`D:/steamcmd/steamapps/workshop/content/294100/3848404785\Languages\ChineseSimplified`（缺译时回退英文原文）

> 共 467 个法术、18 棵亲和树。层号 = 从树核心沿链接的解锁深度（BFS）；数值为法术 1 级基准，尺寸/伤害/射程随法术等级与威能成长。


## 目录

- [反魔法 AntiMagic](#antimagic)（26）
- [血 Blood](#blood)（24）
- [云 Cloud](#cloud)（24）
- [暗 Dark](#dark)（25）
- [死 Death](#death)（31）
- [土 Earth](#earth)（25）
- [爆 Explosion](#explosion)（21）
- [火 Fire](#fire)（33）
- [冰 Ice](#ice)（25）
- [光 Light](#light)（23）
- [雷 Lightning](#lightning)（21）
- [Mana](#mana)（33）
- [金属 Metal](#metal)（31）
- [星 Star](#star)（24）
- [时 Time](#time)（33）
- [水 Water](#water)（23）
- [风 Wind](#wind)（23）
- [木 Wood](#wood)（22）

## 反魔法（AntiMagic）<a id="antimagic"></a>

### 第 1 层

#### **空无之触**（null touch）`MO_Spell_AntiMagic_NullTouch`
- 路径：Nullity；阶位：学徒；瞄准：目标；射程：12；冷却：6s
- 效果：一次反魔法之触：盟友身上的所有诅咒都会解除；敌人则会失去所有护罩与祝福。
- 结算：Nullify(touch=true, who=Anyone, things=false, flights=false)

#### **空无掌**（null palm）`MO_Spell_AntiMagic_NullPalm`
- 路径：Rend；阶位：学徒；瞄准：目标；射程：1.5；施法：0.3s；冷却：3s；近身施放
- 效果：一记掌击，能撕裂落点处的魔法：护罩与祝福，连同对方正在施放的法术一并消除。
- 结算：Nullify(things=false, flights=false)；Strike(damage=11, damageDef=Blunt, stagger=0.6)

### 第 2 层

#### **法术格挡**（spell parry）`MO_Spell_AntiMagic_SpellParry`
- 路径：Reversal；阶位：学徒；瞄准：自身；施法：0.2s；冷却：8s
- 效果：在两秒内，飞向法师的法术会在触及他们之前消散。
- 结算：NullField(follow=true, radius=1.5, duration=2, byLevel=true)

#### **空无之臂**（null arm）`MO_Spell_AntiMagic_NullArm`
- 路径：空洞；阶位：学徒；瞄准：自身；冷却：30s
- 效果：一分钟内，法师的双臂化为反魔法：徒手打击威力更强，且会撕裂被击中者身上的法术。
- 结算：Hediff(hediff=MO_AntiMagic_NullArm, duration=60, byLevel=true)

### 第 3 层

#### **撕裂**（tear）`MO_Spell_AntiMagic_Tear`
- 路径：Rend；阶位：熟练；瞄准：方向；射程：4；长度：3.5；冷却：6s
- 效果：法师徒手在前方空气中一挥，将其撕开：弧线内的人会被割伤，飞过的法术也会消散。
- 结算：Sweep(angle=130, damage=15, damageDef=Cut, armorPenetration=0.2)；NullField(ahead=1.7, radius=1.8, duration=0.8)

#### **返还**（return）`MO_Spell_AntiMagic_Return`
- 路径：Reversal；阶位：熟练；瞄准：自身；冷却：25s
- 效果：在六秒内，飞向法师的法术会原路返回，威力不减。
- 结算：NullField(follow=true, radius=1.8, duration=6, byLevel=true, kind=Return)

### 第 4 层

#### **禁言**（silence）`MO_Spell_AntiMagic_Silence`
- 路径：Nullity；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：25s
- 效果：魔法不再回应一名敌人：其正在施放的法术失败，十秒内无法施放任何法术，包括心灵能力。
- 结算：Counterspell(hediff=MO_AntiMagic_Silenced, duration=10, byLevel=true)

#### **空无之肤**（null skin）`MO_Spell_AntiMagic_NullSkin`
- 路径：空洞；阶位：熟练；瞄准：自身；冷却：45s
- 效果：一分钟内，法术对法师的伤害减半，且任何敌方诅咒都无法附着于其身。
- 结算：Hediff(hediff=MO_AntiMagic_NullSkin, duration=60, byLevel=true)

### 第 5 层

#### **消解**（unmake）`MO_Spell_AntiMagic_Unmake`
- 路径：Rend；阶位：精通；瞄准：目标；射程：1.5；施法：0.4s；冷却：12s；近身施放
- 效果：法师抓住目标，将魔法从其体内撕出：对方持有的法力越多，后果越惨重。其法力也会随之消散。
- 结算：TearOut(damage=16, perMana=0.25, perStage=2.5)

#### **吞噬**（absorb）`MO_Spell_AntiMagic_Absorb`
- 路径：Reversal；阶位：精通；瞄准：自身；引导≤5s；冷却：30s
- 效果：法师生效期间，飞向法师的法术会被吞噬并留存：奉还术会将它们全部掷回。
- 结算：NullField(follow=true, radius=2.4, whileHeld=true, kind=Absorb)

### 第 6 层

#### **空无地界**（null ground）`MO_Spell_AntiMagic_NullGround`
- 路径：Nullity；阶位：精通；瞄准：地点；射程：22；冷却：40s
- 效果：一片三格大小的区域，在二十秒内魔法无法生效：其中的任何人都无法施法，区域内残存的法术会消散，飞入的法术也会破裂。
- 结算：NullField(radius=3, duration=20, silence=Everyone, things=true)

#### **空洞形态**（hollow form）`MO_Spell_AntiMagic_HollowForm`
- 路径：空洞；阶位：精通；瞄准：自身；冷却：150s
- 效果：四十五秒内，法师的全身化为反魔法：法术无法伤害其身，诅咒无法附着，双手能撕裂魔法，行动与打击如暴风般迅猛。
- 结算：Hediff(hediff=MO_AntiMagic_HollowForm, duration=45, byLevel=true)

### 第 7 层

#### **裂隙疾行**（rift run）`MO_Spell_AntiMagic_RiftRun`
- 路径：Rend；阶位：圣者；瞄准：地点；射程：14；施法：0.35s；冷却：20s；位移落点
- 效果：法师沿直线奔跑，在身后撕开世界：挡在路上的人会被割伤，经过的一切法术都被消解。
- 结算：Dash(damage=22, damageDef=Cut, armorPenetration=0.25, stagger=0.8)；Nullify(width=2.2, world=true)

#### **断光波**（beam breaker）`MO_Spell_AntiMagic_BeamBreaker`
- 路径：Reversal；阶位：圣者；瞄准：方向；射程：16；长度：16；冷却：30s
- 效果：法师向前方地面掷出一道切割波：穿过它的每一道光束都会断裂，施术者会踉跄后退，站上去的人也会受到冲击。
- 结算：BreakBeams(width=1.6, stun=2.5)；Sweep(width=1.6, damage=18, damageDef=MO_Null)

### 第 8 层

#### **断绝**（severance）`MO_Spell_AntiMagic_Severance`
- 路径：Nullity；阶位：圣者；瞄准：地点；射程：24；冷却：60s
- 效果：敌人周围六格内的所有魔法在一瞬间被切断：护罩与祝福、法术、召唤出的精灵与复生的亡者，尽数断绝。
- 结算：Nullify(radius=6, world=true)

#### **隐形步**（unseen step）`MO_Spell_AntiMagic_UnseenStep`
- 路径：空洞；阶位：圣者；瞄准：地点；射程：16；施法：0.4s；冷却：30s；位移落点
- 效果：法师穿过裂隙抵达视线可及之处，随后十秒内魔法无法锁定他们：没有法师能瞄准他们，已经施放出的法术也会消散。
- 结算：Teleport(delay=0.12)；Hediff(hediff=MO_AntiMagic_Unseen, duration=10, byLevel=true)；NullField(follow=true, radius=1.2, duration=10, byLevel=true)

### 第 9 层

#### **空洞坠击**（hollow fall）`MO_Spell_AntiMagic_HollowFall`
- 路径：Rend；阶位：王；瞄准：地点；射程：18；冷却：45s；位移落点
- 效果：法师跃起后砸向一处落点，着陆处会裂开一个虚无之洞：在那里由法术造就的一切都被抹除，站在附近的人也会受到冲击。
- 结算：Leap；Burst(radius=3, damage=30, damageDef=Blunt, spareCaster=true, stun=1.5)；Nullify(radius=4, world=true)

#### **奉还**（give back）`MO_Spell_AntiMagic_GiveBack`
- 路径：Reversal；阶位：王；瞄准：目标/Enemies；射程：26；冷却：30s
- 效果：将法师吞噬的魔法，一次性全部掷回给一个敌人，并在其周围爆裂。
- 结算：GiveBack(damage=24, radius=2.2)

### 第 10 层

#### **封核**（core seal）`MO_Spell_AntiMagic_CoreSeal`
- 路径：Nullity；阶位：王；瞄准：目标/Enemies；射程：24；冷却：90s
- 效果：将一名敌人的法核封印一天：其法力尽失，法术威力也只剩原先的一半。
- 结算：TearOut(damage=0, perMana=0, perStage=0, strip=false)；Hediff(hediff=MO_AntiMagic_CoreSealed, duration=1000)

#### **虚无之契**（pact of nothing）`MO_Spell_AntiMagic_PactOfNothing`
- 路径：空洞；阶位：王；瞄准：自身；冷却：120s
- 效果：法师分享自己的反魔法之力：周围八格内的所有友军获得四十秒的空无之肤。
- 结算：Hediff(hediff=MO_AntiMagic_NullSkin, duration=40, byLevel=true, radius=8)

### 第 11 层

#### **碎裂撕扯**（shred）`MO_Spell_AntiMagic_Shred`
- 路径：Rend；阶位：皇；瞄准：自身；长度：4.5；冷却：60s
- 效果：四秒内，法师以双手撕扯周围的一切：四格半范围内的每个敌人都会被反复切割，且法术在那里无法生效。
- 结算：Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；Sweep(angle=360, damage=8, damageDef=Cut, armorPenetration=0.2)；NullField(follow=true, radius=4.5, duration=4.2, things=true)

#### **虚无壁垒**（bulwark of nothing）`MO_Spell_AntiMagic_BulwarkOfNothing`
- 路径：Reversal；阶位：皇；瞄准：自身；冷却：120s
- 效果：半分钟内，瞄准法师周围六格内任何人的法术都会转向法师，并在那里消散。
- 结算：NullField(follow=true, radius=6, duration=30, byLevel=true, kind=Draw)；Hediff(hediff=MO_AntiMagic_Bulwark, duration=30, byLevel=true)

### 第 12 层

#### **领域**（domain）`MO_Spell_AntiMagic_Domain`
- 路径：Nullity；阶位：皇；瞄准：自身；冷却：180s
- 效果：法师周围十格内的区域在半分钟内成为只有反魔法生效的领域：敌人施加在那里的一切魔法，在领域展开的那一刻就被消解。
- 结算：NullField(radius=10, duration=30, byLevel=true, silence=Everyone, things=true)；Nullify(radius=10, world=true)

### 第 13 层

#### **归零**（zero）`MO_Spell_AntiMagic_Zero`
- 路径：空洞；阶位：神；瞄准：自身；冷却：1800s
- 效果：四十五秒内，任何魔法都无法触及法师：法术在触及其身之前就会消散，附近的法师无法施法，而法师的赤手能撕裂所遇到的任何魔法。
- 结算：Hediff(hediff=MO_AntiMagic_Zero, duration=45, byLevel=true)；NullField(follow=true, radius=4, duration=45, byLevel=true, silence=Enemies, things=true)

#### **无魔世界**（world without magic）`MO_Spell_AntiMagic_WorldWithoutMagic`
- 路径：Nullity；阶位：神；瞄准：自身；冷却：3600s
- 效果：一分钟内，世间不存在魔法：地图上的每一道法术都被抹除，所有护罩、祝福与诅咒尽数剥落，精灵与复生者倒下，任何人——无论敌我，包括法师本人——都无法施法。
- 结算：Nullify(map=true, who=Anyone, curses=true, world=true, hediff=MO_AntiMagic_Silenced, duration=60, self=true, picture=0.6)

### 领域（Domain）

#### **法力领域：无何有之乡**（Mana Domain: Nowhere）`MO_Spell_AntiMagic_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：反魔法法术的巅峰：法师的法力化作无何有之乡，铺展周身、随其同行。在其中，他们每一记反魔法法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，任何敌方法术都不得在该领域内施展。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 血（Blood）<a id="blood"></a>

### 第 1 层

#### **输血**（transfuse）`MO_Spell_Blood_Transfuse`
- 路径：输血；阶位：学徒；瞄准：目标/Allies；射程：14；冷却：3s
- 效果：将施术者的血化作光送入盟友体内：治愈他们。
- 结算：Heal(amount=14, tend=true, tendQuality=0.6, casterCost=4)

#### **水蛭**（leech）`MO_Spell_Blood_Leech`
- 路径：血脉；阶位：学徒；瞄准：目标/Enemies；射程：3；长度：3；引导≤2.4s；冷却：6s
- 效果：维持期间，不断将触手可及的目标之血抽入施术者体内。
- 结算：Cone(angle=44, interval=0.3, damage=2.2, damageDef=Cut, armorPenetration=0.5, pawnsOnly=true, leech=0.8, onHit=)

### 第 2 层

#### **止血**（stanch）`MO_Spell_Blood_Stanch`
- 路径：输血；阶位：学徒；瞄准：目标/Allies；射程：6；冷却：6s
- 效果：用伤口自身之血凝成的水晶，封住那道流血的伤口。
- 结算：Heal(amount=3, tend=true, tendQuality=0.9, bloodLoss=0.1)；Hediff(hediff=MO_Blood_Sealed, duration=25)

#### **血针**（blood needle）`MO_Spell_Blood_BloodNeedle`
- 路径：大出血；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一记掷向单一目标的血针，针尖已硬化成晶。渗血之路的第一记法术。
- 结算：Strike(damage=11, damageDef=Stab, armorPenetration=0.3, leech=0.25, onHit=)

### 第 3 层

#### **绽脉**（open veins）`MO_Spell_Blood_OpenVeins`
- 路径：血脉；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：8s
- 效果：在目标身上绽开一道道光之伤口，令其流血。
- 结算：Strike(damage=4, damageDef=Cut, armorPenetration=0.2, hits=4)；Hediff(hediff=MO_Blood_Opened, duration=24)

#### **剖裂**（rend）`MO_Spell_Blood_Rend`
- 路径：血脉；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：5s；近身施放
- 效果：法师上前近身，将对方抓裂开来。伤口流血不止，损失的一部分会回到法师身上：法师自己的伤口也随比例愈合。
- 结算：Strike(damage=18, damageDef=Scratch, armorPenetration=0.3, leech=0.5)

### 第 4 层

#### **血契**（blood pact）`MO_Spell_Blood_BloodPact`
- 路径：血契；阶位：熟练；瞄准：自身；冷却：60s
- 效果：施术者把自己的血交给法术，再收回来时便更强。
- 结算：Heal(amount=0, casterCost=10)；Hediff(hediff=MO_Blood_Pledge, duration=45, severityByLevel=true)

#### **血鞭**（blood whip）`MO_Spell_Blood_BloodWhip`
- 路径：大出血；阶位：熟练；瞄准：目标/Enemies；射程：3；施法：0.4s；冷却：4s
- 效果：一道血鞭自施术者手中甩出：带攻击距离的近战，可抽中三格以内的目标。
- 结算：Strike(damage=17, damageDef=Cut, armorPenetration=0.3, stagger=0.8, leech=0.35, onHit=)

### 第 5 层

#### **血缚**（blood bind）`MO_Spell_Blood_BloodBind`
- 路径：血脉；阶位：精通；瞄准：目标/Enemies；射程：20；冷却：20s
- 效果：血液自目标周身涌起，在其四周凝成水晶，将其束缚。
- 结算：Hediff(hediff=MO_Blood_Bound, duration=6, byLevel=true)

### 第 6 层

#### **强心**（vitalize）`MO_Spell_Blood_Vitalize`
- 路径：输血；阶位：精通；瞄准：目标/Allies；射程：14；冷却：40s
- 效果：一名盟友的心脏搏动强劲而平稳：他们感觉不到疼痛，战斗中的出手也更快。
- 结算：Hediff(hediff=MO_Blood_Vigour, duration=40, severityByLevel=true)

#### **绯红甲**（crimson armor）`MO_Spell_Blood_CrimsonArmor`
- 路径：血契；阶位：精通；瞄准：自身；冷却：75s
- 效果：施术者的血液在其肩胸处凝结成一袭红宝石般的铠甲。
- 结算：Hediff(hediff=MO_Blood_Plated, duration=60, severityByLevel=true)

#### **血爆**（hemoburst）`MO_Spell_Blood_Hemoburst`
- 路径：大出血；阶位：精通；瞄准：目标/Enemies；射程：22；冷却：10s
- 效果：目标自身的血液搏动两次，随后化作尖刺从其体内迸出。
- 结算：Strike(damage=26, damageDef=Stab, armorPenetration=0.5, stagger=1.2, leech=0.35, onHit=)

### 第 8 层

#### **血灵**（sanguis）`MO_Spell_Blood_Sanguis`
- 路径：血契；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只血灵。血之精魂：它向召唤者的敌人射出血针。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回鲜血。
- 结算：Summon(kind=MO_Summon_Sanguis, count=1, duration=60, casts=MO_Spell_Blood_BloodNeedle, detect=14, interval=2.5)

#### **血傀儡**（marionette）`MO_Spell_Blood_Marionette`
- 路径：血脉；阶位：圣者；瞄准：目标/Enemies；射程：22；冷却：45s
- 效果：道道血线自一条悬于目标上方的晶条垂下：施术者如同操纵提线人偶一般操纵他们。
- 结算：Control(duration=8)

#### **绯红镰**（crimson scythe）`MO_Spell_Blood_CrimsonScythe`
- 路径：大出血；阶位：圣者；瞄准：方向；射程：4；长度：4；施法：0.5s；冷却：10s
- 效果：一柄凝硬血液铸成的大弯刀，横扫施术者面前攻击范围内的一切。
- 结算：Sweep(angle=160, damage=30, damageDef=Cut, armorPenetration=0.4, stagger=1, leech=0.4, onHit=)

### 第 9 层

#### **净化**（purge）`MO_Spell_Blood_Purge`
- 路径：输血；阶位：圣者；瞄准：目标/Allies；射程：12；冷却：15s
- 效果：从盟友体内将病气化作黑色腐液抽出，随后焚尽。
- 结算：Heal(amount=8, tend=true, tendQuality=0.6, cure=)

### 第 10 层

#### **不死**（undying）`MO_Spell_Blood_Undying`
- 路径：血契；阶位：王；瞄准：自身；冷却：360s
- 效果：当法师倒下时，其血液便缠绕周身结成一个茧，再度搏动，而法师会自茧中站起。
- 结算：Hediff(hediff=MO_Blood_UndyingWard, duration=180, byLevel=true)

#### **放血**（exsanguinate）`MO_Spell_Blood_Exsanguinate`
- 路径：血脉；阶位：王；瞄准：自身；长度：6.5；冷却：50s
- 效果：将施术者周围一切的血液抽出，聚成其头顶的血球，再收入己身。
- 结算：Sweep(angle=360, damage=18, damageDef=Cut, armorPenetration=0.6, leech=0.9, onHit=)；Heal(amount=12, tend=true, tendQuality=0.6, bloodLoss=0.4)

#### **血棘园**（thorn garden）`MO_Spell_Blood_ThornGarden`
- 路径：大出血；阶位：王；瞄准：地点；射程：26；冷却：40s
- 效果：目标周围的土地渗出血泊，凝硬的血棘从中四处迸出。
- 结算：Burst(radius=3.6, damage=50, damageDef=Stab, armorPenetration=0.4, spareCaster=true, leech=0.25, onHit=)；Zone(radius=3.6, duration=12, interval=1, damage=3, damageDef=Stab, hediff=MO_Blood_Mired, severity=0.5, leech=0.2)

### 第 12 层

#### **绯红蛇**（crimson serpent）`MO_Spell_Blood_CrimsonSerpent`
- 路径：大出血；阶位：皇；瞄准：目标/Enemies；射程：20；冷却：20s
- 效果：一条血蛇自施术者身旁的地面迸出，扑向目标。
- 结算：Strike(damage=70, damageDef=Stab, armorPenetration=0.6, stagger=1.5, stun=1.5, leech=0.5, onHit=)

#### **脉裂**（rupture）`MO_Spell_Blood_Rupture`
- 路径：血脉；阶位：皇；瞄准：目标/Enemies；射程：26；冷却：90s
- 效果：令视线中某人的血管亮起，催动其心跳直至爆裂，将其血液泼洒周遭。
- 结算：Hediff(hediff=MO_Blood_Swelling, duration=2.1)；Strike(damage=300, damageDef=Bomb, armorPenetration=1)；Burst(radius=4.5, damage=40, damageDef=Bomb, armorPenetration=0.3, spareCaster=true, leech=0.3, onHit=)

### 第 14 层

#### **亘古之血**（blood of ages）`MO_Spell_Blood_BloodOfAges`
- 路径：输血；阶位：神；瞄准：目标；射程：20；冷却：600s
- 效果：将某人封入一只以其自身之血构成的沙漏，并把它饮干。其岁月流入施术者体内：受术者会因此衰老，甚至可能因此丧命；施术者则变得年轻，岁月之疾也随之消退。
- 结算：Hediff(hediff=MO_Blood_ShutIn, duration=4.8)；Age(years=80, casterYears=-10, minAge=18, cureAge=true, kill=true)

#### **绯红之心**（crimson heart）`MO_Spell_Blood_CrimsonHeart`
- 路径：大出血；阶位：神；瞄准：地点；射程：34；冷却：600s
- 效果：一颗堡垒大小的心脏在战场上空搏动三次，随即炸开。
- 结算：Burst(radius=12, damage=220, damageDef=Bomb, armorPenetration=0.5, spareCaster=true, leech=0.3, onHit=)；Zone(radius=14, duration=12, interval=1, damage=5, damageDef=Cut, hediff=MO_Blood_Mired, severity=0.5, leech=0.1)；Heal(radius=14, amount=30, tend=true, tendQuality=0.6)

### 领域（Domain）

#### **法力领域：绯红王庭**（Mana Domain: Crimson Court）`MO_Spell_Blood_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：鲜血系法术的巅峰：法师的法力化作绯红王庭，铺展周身、随其同行。在其中，他们每一记鲜血系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，敌人会流血不止，法师一方则缓缓愈合。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 云（Cloud）<a id="cloud"></a>

### 第 1 层

#### **云荫**（shade）`MO_Spell_Cloud_Shade`
- 路径：雨云；阶位：学徒；瞄准：地点；射程：16；冷却：5s
- 效果：在一处地点上空停驻一朵云，历时两分钟。遮在云下的我方所有人（施术者亦然）都避开日晒保持清凉，并缓缓愈合伤口。
- 结算：Zone(radius=2.5, duration=120, interval=1, hediff=MO_Cloud_Shaded, severity=1, alliesOnly=true)

#### **云弹**（cloud shot）`MO_Spell_Cloud_CloudShot`
- 路径：积云；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一团浓云掷向单一目标。积云之路的第一记法术。
- 结算：Strike(damage=8, damageDef=Blunt, armorPenetration=0.05, stagger=1.5)

### 第 2 层

#### **绒云羊**（fleece lamb）`MO_Spell_Cloud_FogBreath`
- 路径：层云；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：向目标地点召唤一只绒云羊。一头慵倦欲睡的云之羔羊，为召唤者一方的伤者遮护伤痛。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_FleeceLamb, count=1, duration=60, casts=MO_Spell_Cloud_Shade, allies=true, detect=12, interval=8)

### 第 3 层

#### **云轿**（cloud litter）`MO_Spell_Cloud_CloudLitter`
- 路径：雨云；阶位：学徒；瞄准：目标/Allies；射程：16；冷却：5s
- 效果：一朵低云托起某物或某人，并载其而行。被击倒的盟友会被抬送上床。
- 结算：Rescue；MageHand

#### **雾兔**（mist hare）`MO_Spell_Cloud_Cloudburst`
- 路径：积云；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：向目标地点召唤一只雾兔。一只敏捷的云雾之兔。它会跟随召唤者并肩作战75秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_MistHare, count=1, duration=75)

#### **云裹**（shroud）`MO_Spell_Cloud_Shroud`
- 路径：层云；阶位：熟练；瞄准：目标/Enemies；射程：18；冷却：15s
- 效果：一团云在目标头顶合拢：他们什么也看不见，呼吸也变得困难。
- 结算：Hediff(hediff=MO_Cloud_Shrouded, duration=15, byLevel=true)

### 第 4 层

#### **踏云**（cloud step）`MO_Spell_Cloud_CloudStep`
- 路径：卷云；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：一朵小云来到盟友脚下，载着他们越过一切。
- 结算：Hediff(hediff=MO_Cloud_CloudStep, duration=40, byLevel=true)

#### **安眠掌**（lullaby palm）`MO_Spell_Cloud_LullabyPalm`
- 路径：卷云；阶位：熟练；瞄准：目标；射程：1.5；施法：0.4s；冷却：20s；近身施放
- 效果：法师近身，将一只手掌搭上对方。一团云如枕头般轻柔地合拢在其头部四周，随即应声睡倒：身上不留一点痕迹。
- 结算：Hediff(hediff=MO_Cloud_Lulled, duration=20, byLevel=true)

### 第 5 层

#### **云床**（cloud bed）`MO_Spell_Cloud_CloudBed`
- 路径：雨云；阶位：熟练；瞄准：地点；射程：12；冷却：30s
- 效果：一张云做的床，可供一人随处入睡，历时约十四小时。躺在其中的人（施术者亦然）休息得比寻常床铺快五分之一，伤口也会缓缓愈合。一张留给远行之夜的床。
- 结算：Wall(shape=Ring, radius=0, duration=600)；Zone(radius=0.9, duration=600, interval=1, hediff=MO_Cloud_Bedded, severity=1, alliesOnly=true)

#### **云拳**（cloud fist）`MO_Spell_Cloud_CloudFist`
- 路径：积云；阶位：精通；瞄准：目标/Enemies；射程：22；冷却：10s
- 效果：一只马车大小的云之拳头，自施术者掷向目标。
- 结算：Strike(damage=20, damageDef=Blunt, armorPenetration=0.1, stagger=2)；Knockback(distance=2, wallStun=1)

### 第 6 层

#### **云野牛**（cloud bison）`MO_Spell_Cloud_FogBank`
- 路径：层云；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：向目标地点召唤一只云野牛。一头温驯的积云巨牛，挡在路前。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_CloudBison, count=1, duration=90)

### 第 7 层

#### **下击暴流**（downburst）`MO_Spell_Cloud_Downburst`
- 路径：积云；阶位：圣者；瞄准：地点；射程：24；冷却：20s；需露天
- 效果：浓云在目标上空汇聚，一道云柱自云中笔直砸下。
- 结算：Burst(radius=1.6, damage=45, damageDef=Blunt, armorPenetration=0.15, stun=2)

### 第 8 层

#### **引光**（sunshaft）`MO_Spell_Cloud_Sunshaft`
- 路径：雨云；阶位：精通；瞄准：地点；射程：18；冷却：120s；需露天
- 效果：在目标地点上空拨开云层：阳光洒落该处，无论此刻是何时或何种天气。
- 结算：Spawn(duration=250)

#### **云灵**（nephele）`MO_Spell_Cloud_Nephele`
- 路径：卷云；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只云灵。云之精魂：为召唤者一方的伤者遮护伤痛。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_Nephele, count=1, duration=60, casts=MO_Spell_Cloud_Shade, allies=true, detect=12, interval=8)

#### **白茫**（whiteout）`MO_Spell_Cloud_Whiteout`
- 路径：层云；阶位：圣者；瞄准：地点；射程：22；冷却：60s
- 效果：一片云海铺覆于一片区域上。身处其间的人会迷失在这片云中。
- 结算：Smoke(radius=5)；Zone(radius=5, duration=30, interval=0.5, hediff=MO_Cloud_Lost, severity=1)

### 第 9 层

#### **云顶**（cloud roof）`MO_Spell_Cloud_CloudRoof`
- 路径：雨云；阶位：圣者；瞄准：地点；射程：22；冷却：120s；无视视野；需露天
- 效果：在一处露天区域上空拉起一道云顶：天上落下之物不再落于此处。
- 结算：Roof(radius=4.5, duration=500, roof=RoofConstructed)

#### **冰雹暴**（hailstorm）`MO_Spell_Cloud_Hailstorm`
- 路径：积云；阶位：王；瞄准：地点；射程：26；冷却：60s；需露天
- 效果：一层浓云罩住七格大小的地面，冰雹自云中倾泻而下。
- 结算：Barrage(radius=3.5, count=18, duration=2.6, seek=0.5, effects=)；Zone(radius=3.5, duration=2.6, interval=0.5, damage=2, damageDef=Blunt)

### 第 10 层

#### **凌云行**（skywalk）`MO_Spell_Cloud_Skywalk`
- 路径：卷云；阶位：王；瞄准：地点；射程：22；施法：0.1s；冷却：60s；位移落点；无视视野；需露天
- 效果：法师化作云升上天空，越过途中的一切障碍，再落回地面。
- 结算：Hediff(hediff=MO_Cloud_Aloft, duration=3.1)；Teleport(delay=3.1)；Burst(radius=1.5, damage=6, damageDef=Blunt, stagger=1.5, spareCaster=true)

#### **雷云公羊**（thunderhead ram）`MO_Spell_Cloud_Squall`
- 路径：层云；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：向目标地点召唤一只雷云公羊。风暴云凝成的公羊，其冲锋可将人震晕。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_ThunderheadRam, count=1, duration=90)

### 第 11 层

#### **云象**（cloud elephant）`MO_Spell_Cloud_CloudElephant`
- 路径：卷云；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：向目标地点召唤一只云象。一头白色积云凝成的大象，为召唤者一方的伤者洒下荫凉。它会跟随召唤者并肩作战100秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_CloudElephant, count=1, duration=100, casts=MO_Spell_Cloud_Shade, allies=true, detect=12, interval=4)

### 第 12 层

#### **云巨人**（cloud titan）`MO_Spell_Cloud_CloudTitan`
- 路径：积云；阶位：皇；瞄准：地点；射程：28；引导≤10s；冷却：90s；需露天
- 效果：两条房舍般粗的云臂自天而降，在施术者引导期间不停捶打目标。
- 结算：Lance(radius=1.5, interval=0.8, damage=35, damageDef=Blunt, armorPenetration=0.4)

#### **麒麟**（qilin）`MO_Spell_Cloud_Qilin`
- 路径：卷云；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：向目标地点召唤一只麒麟。一头步行于云端的巨大麒麟：下击暴流会砸向召唤者的敌人。它会跟随召唤者并肩作战120秒，时限已到或被击倒时，它会化回云雾。
- 结算：Summon(kind=MO_Summon_Qilin, count=1, duration=120, casts=MO_Spell_Cloud_Downburst, detect=14, interval=6)

### 第 13 层

#### **天倾**（heavenfall）`MO_Spell_Cloud_Heavenfall`
- 路径：积云；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：天空轰然砸落在目标身上。这一切过去之后，那里便是一片晴天。
- 结算：BreakRoof(radius=6)；Burst(radius=12, damage=200, damageDef=Blunt, armorPenetration=0.4, stun=4, spareCaster=true)；Weather(weather=Clear, duration=1000)

### 领域（Domain）

#### **法力领域：阿瓦隆**（Mana Domain: Avalon）`MO_Spell_Cloud_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：云系法术的巅峰：法师的法力化作阿瓦隆，铺展周身、随其同行。在其中，他们每一记云系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，迷雾搅乱敌人的瞄准，法师一方则缓缓得到修复。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 暗（Dark）<a id="dark"></a>

### 第 1 层

#### **黑涡**（black vortex）`MO_Spell_Dark_BlackVortex`
- 路径：攫握；阶位：学徒；瞄准：目标/Enemies；射程：16；冷却：8s
- 效果：施术者之手牵引：目标被拖拽至其身前。
- 结算：Strike(damage=5, damageDef=Crush, armorPenetration=0.2, stagger=1.2, onHit=)；Knockback(toward=Caster, distance=14, wallStun=1.5)

#### **暗烬**（dark ember）`MO_Spell_Dark_DarkEmber`
- 路径：深渊；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：2s
- 效果：一团黑色火球掷向单一目标。它在落点不会炸开，而是收紧闭合。深渊之路的第一记法术。
- 结算：Strike(damage=10, damageDef=Burn, armorPenetration=0.3, stagger=0.6, onHit=)

### 第 2 层

#### **吞噬**（devour）`MO_Spell_Dark_Devour`
- 路径：空洞；阶位：学徒；瞄准：地点；射程：14；冷却：4s
- 效果：一道巨口在不讨喜之物脚下的大地张开，将其一口吞没。
- 结算：Devour(radius=1)

#### **影鼠**（shade rats）`MO_Spell_Dark_ShadeRats`
- 路径：暗影；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：向目标地点召唤3只影鼠。三只成群扑咬召唤者敌人的暗影之鼠。它们会跟随召唤者并肩作战60秒，时限已到或被击倒时，它们会化回暗影。
- 结算：Summon(kind=MO_Summon_ShadeRats, count=3, duration=60)

### 第 3 层

#### **影缚**（shadow bind）`MO_Spell_Dark_ShadowBind`
- 路径：攫握；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：18s
- 效果：目标自己的影子攫住他们，将他们钉在原地；束缚期间，他们的力量不断流入影中。
- 结算：Hediff(hediff=MO_Dark_ShadowBound, duration=6, byLevel=true)；Strike(damage=6, damageDef=Burn, armorPenetration=0.2, onHit=)；ManaFlow(drain=true, amount=20)

### 第 4 层

#### **影爪**（shadow claw）`MO_Spell_Dark_ShadowClaw`
- 路径：攫握；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：8s；近身施放
- 效果：法师近身时，一团黑火凝成的利爪自其四周升起并合拢。铠甲无法阻挡，被夺走的力量暂时归法师所有。
- 结算：Strike(damage=20, damageDef=Scratch, armorPenetration=2)；Hediff(hediff=MO_Dark_Sapped, duration=15, severityByLevel=true)；Hediff(hediff=MO_Dark_Stolen, duration=15, severityByLevel=true)

#### **密藏**（hoard）`MO_Spell_Dark_Hoard`
- 路径：空洞；阶位：熟练；瞄准：地点；射程：12；冷却：30s
- 效果：在黑暗中开启一扇门。送入其中的东西会被完好保存，待门再度开启时可原样取回。
- 结算：Wall(shape=Ring, radius=0, duration=900)

#### **影犬**（shadow hound）`MO_Spell_Dark_BlackTide`
- 路径：深渊；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：向目标地点召唤一只影犬。一头精瘦的黑火之犬。它会跟随召唤者并肩作战75秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_ShadowHound, count=1, duration=75)

#### **夜幕披风**（nightcloak）`MO_Spell_Dark_Nightcloak`
- 路径：暗影；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：30s
- 效果：黑暗缠上盟友并伴其左右。他们难以被看见，更难被击中。
- 结算：Hediff(hediff=MO_Dark_Nightcloaked, duration=40, byLevel=true)

### 第 5 层

#### **夜鸦**（night raven）`MO_Spell_Dark_Nightfall`
- 路径：空洞；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：向目标地点召唤一只夜鸦。自空中投掷暗烬的暗影渡鸦。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_NightRaven, count=1, duration=90, casts=MO_Spell_Dark_DarkEmber, detect=14, interval=4)

### 第 6 层

#### **引力井**（gravity well）`MO_Spell_Dark_GravityWell`
- 路径：深渊；阶位：精通；瞄准：地点；射程：24；冷却：25s
- 效果：目标脚下的地面化为漏斗，将附近之物吸入其中，随即收紧闭合。
- 结算：Knockback(toward=Point, radius=5, distance=4, enemiesOnly=false, wallStun=0.5)；Zone(radius=5, duration=1.9, interval=0.5, pull=1, hediff=MO_Dark_Weighed, severity=0.5)；Burst(radius=2.6, damage=38, damageDef=Crush, armorPenetration=0.4, stun=1, spareCaster=true, onHit=)

### 第 7 层

#### **遗忘**（oblivion）`MO_Spell_Dark_Oblivion`
- 路径：空洞；阶位：圣者；瞄准：目标/Allies；射程：12；冷却：300s
- 效果：从某人脑中取走一段记忆，且它不会回来。
- 结算：Forget；Calm(radius=0)；Hediff(hediff=MO_Dark_Burdened, duration=90)

### 第 8 层

#### **重地**（heavy ground）`MO_Spell_Dark_HeavyGround`
- 路径：攫握；阶位：圣者；瞄准：地点；射程：22；引导≤12s；冷却：40s
- 效果：五格大小的地面，其中一切物体的重量变为十倍，持续到施术者撤去为止。
- 结算：Zone(radius=2.5, bound=true, interval=0.5, damage=3, damageDef=Crush, hediff=MO_Dark_Weighed, severity=0.5)

#### **黑日**（black sun）`MO_Spell_Dark_BlackSun`
- 路径：深渊；阶位：圣者；瞄准：地点；射程：26；冷却：45s
- 效果：一团黑色火焰凝成的太阳在目标上空成形，随即向内坍缩。
- 结算：Knockback(toward=Point, radius=5.5, distance=3, enemiesOnly=false, wallStun=0.5)；Zone(radius=5, duration=1.9, interval=0.5, pull=1, damage=4, damageDef=Burn, hediff=MO_Dark_Weighed, severity=0.5)；Burst(radius=3.2, damage=75, damageDef=Burn, armorPenetration=0.6, stun=1.5, spareCaster=true, onHit=)

### 第 9 层

#### **夜灵**（nyx）`MO_Spell_Dark_Nyx`
- 路径：暗影；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只夜灵。夜之精魂：它向召唤者的敌人投掷暗烬。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_Nyx, count=1, duration=60, casts=MO_Spell_Dark_DarkEmber, detect=14, interval=2.5)

### 第 10 层

#### **事象视界**（event horizon）`MO_Spell_Dark_EventHorizon`
- 路径：攫握；阶位：王；瞄准：地点；射程：26；冷却：60s
- 效果：一座黑暗穹顶笼罩目标及其周围。其中无一物能够离开。
- 结算：Wall(shape=Ring, radius=3.5, duration=6)；Zone(radius=3.5, duration=6, interval=0.5, hediff=MO_Dark_ShutIn, severity=0.5)

#### **释放**（liberation）`MO_Spell_Dark_Liberation`
- 路径：深渊；阶位：王；瞄准：地点；射程：28；冷却：60s
- 效果：暗影所吞噬的一切，此刻从目标脚下的地面一齐掷出。
- 结算：Burst(radius=4.2, damage=100, damageDef=Burn, armorPenetration=0.6, stagger=1.5, spareCaster=true, onHit=)；Knockback(toward=Out, radius=4.5, distance=4, enemiesOnly=false, wallStun=1)；Zone(radius=4.5, duration=5, interval=0.5, damage=5, damageDef=Burn, onHit=)

#### **噩梦**（nightmare）`MO_Spell_Dark_Nightmare`
- 路径：暗影；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：向目标地点召唤一匹噩梦。一匹黑火凝成的战马。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_Nightmare, count=1, duration=90)

### 第 11 层

#### **空洞化**（hollowing）`MO_Spell_Dark_Hollowing`
- 路径：空洞；阶位：神；瞄准：目标；射程：20；冷却：600s
- 效果：在某人身上洞穿一口，将其亲和之光撕出。施术者获得那份亲和及其中习得的法术；被掏空者仅剩原始法力。暗魔法师可以继续从他人身上夺取，光系亦然。
- 结算：Strike(damage=70, damageDef=Burn, armorPenetration=0.9, stun=2, onHit=)；Counterspell(hediff=MO_Mana_Silenced, duration=90, byLevel=true)；TakeAffinity；Hediff(hediff=MO_Dark_Hollowed, duration=90, byLevel=true)；ManaFlow(drain=true, amount=150)；Hediff(hediff=MO_Dark_Fed, duration=90, byLevel=true)

#### **影遁**（shadowstep）`MO_Spell_Dark_Shadowstep`
- 路径：暗影；阶位：王；瞄准：地点；射程：18；施法：0.3s；冷却：20s；位移落点；无视视野
- 效果：法师沉入自己的影子，再自另一道影子中浮出。
- 结算：Teleport(delay=0.7)

#### **暗影豹**（umbral panther）`MO_Spell_Dark_UmbralPanther`
- 路径：暗影；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：向目标地点召唤一只暗影豹。一头毛皮油亮的暗影巨豹。它会跟随召唤者并肩作战100秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_UmbralPanther, count=1, duration=100)

### 第 12 层

#### **蚀日**（eclipse）`MO_Spell_Dark_Eclipse`
- 路径：深渊；阶位：皇；瞄准：地点；射程：30；冷却：90s
- 效果：一枚虚无之盘滑过战场，其阴影所覆之处皆有黑火升起。
- 结算：Condition(condition=Eclipse, hours=0.4)；Barrage(radius=5, count=7, duration=0.6, seek=0.85, effects=)；Zone(radius=5, duration=8, interval=0.5, damage=4, damageDef=Burn, onHit=)

#### **暗影巨兽**（umbral behemoth）`MO_Spell_Dark_UmbralBehemoth`
- 路径：暗影；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：向目标地点召唤一只暗影巨兽。一头顶角的黑火巨兽。它会跟随召唤者并肩作战120秒，时限已到或被击倒时，它会化回暗影。
- 结算：Summon(kind=MO_Summon_UmbralBehemoth, count=1, duration=120, casts=MO_Spell_Dark_DarkEmber, detect=14, interval=2)

### 第 14 层

#### **黑洞**（black hole）`MO_Spell_Dark_BlackHole`
- 路径：深渊；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一个洞在战场上空张开。它吞噬一切，然后闭合。
- 结算：Knockback(toward=Point, radius=14, distance=7, enemiesOnly=false, wallStun=1)；Zone(radius=12, duration=6.4, interval=0.5, pull=1.5, damage=8, damageDef=Burn, hediff=MO_Dark_Weighed, severity=0.5, onHit=)；Burst(radius=12, damage=280, damageDef=Bomb, armorPenetration=1, stun=3, spareCaster=true, onHit=)；Knockback(toward=Out, radius=12, distance=6, enemiesOnly=false, wallStun=2)；Hediff(hediff=MO_Dark_Owed, duration=25)

### 领域（Domain）

#### **法力领域：深渊**（Mana Domain: Abyss）`MO_Spell_Dark_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：暗影系法术的巅峰：法师的法力化作深渊，铺展周身、随其同行。在其中，他们每一记暗影系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，敌人几乎无法视物。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 死（Death）<a id="death"></a>

### 第 1 层

#### **起尸**（raise dead）`MO_Spell_Death_RaiseDead`
- 路径：Arise；阶位：学徒；瞄准：目标；射程：16；冷却：20s
- 效果：一具人或兽的尸体站起来为法师而战，持续一分钟后再次倒下。它感觉不到疼痛，无需进食，但绝不会停下。
- 结算：Raise(duration=60)

#### **死亡之球**（death orb）`MO_Spell_Death_DeathOrb`
- 路径：Ankhseram；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一颗黑色球体掷向单个敌人。
- 结算：Strike(damage=10, damageDef=MO_Death)

### 第 2 层

#### **麻木**（numb）`MO_Spell_Death_Numb`
- 路径：Undeath；阶位：学徒；瞄准：自身；冷却：30s
- 效果：一分钟内，法师停止感受疼痛。
- 结算：Hediff(hediff=MO_Death_Numb, duration=60, byLevel=true)

### 第 3 层

#### **死神之触**（death's touch）`MO_Spell_Death_DeathsTouch`
- 路径：Reaper；阶位：学徒；瞄准：目标；射程：1.5；施法：0.3s；冷却：3s；近身施放
- 效果：法师近身，将死亡触及对方：一股寒意侵入其身，使其变得迟缓。
- 结算：Strike(damage=12, damageDef=MO_Death, onHit=)

#### **坟墓之握**（grave grasp）`MO_Spell_Death_GraveGrasp`
- 路径：Arise；阶位：熟练；瞄准：地点；射程：22；冷却：15s
- 效果：目标地点周围的地面变得焦黑冰冷，牢牢攫住站在其上的人。
- 结算：Burst(radius=2.5, damage=6, damageDef=MO_Death, falloff=false, stun=3)

#### **死地**（dead ground）`MO_Spell_Death_DeadGround`
- 路径：Ankhseram；阶位：熟练；瞄准：地点；射程：22；冷却：25s
- 效果：三格大小的地面就此死去：其上的植物枯萎，站在其中的人会被缓缓侵蚀。
- 结算：Zone(radius=3, duration=15, interval=1, damage=4, damageDef=MO_Death)；ClearPlants(radius=3, wildOnly=false)

#### **灵魂收割**（soul harvest）`MO_Spell_Death_SoulHarvest`
- 路径：Souls；阶位：学徒；瞄准：自身；冷却：10s
- 效果：法师将其持有的灵魂燃烧转化为法力，需要多少烧多少；周围尚未收取的死者灵魂会被最先取用。
- 结算：Harvest(radius=10, mana=10)

### 第 4 层

#### **黑镰**（scythe）`MO_Spell_Death_Scythe`
- 路径：Reaper；阶位：熟练；瞄准：方向；射程：4；长度：3.5；冷却：6s
- 效果：黑烟凝成的镰刀在法师面前挥出一记斩击。
- 结算：Sweep(angle=140, damage=18, damageDef=Cut, armorPenetration=0.3)

#### **骨甲**（bone armor）`MO_Spell_Death_BoneArmor`
- 路径：Undeath；阶位：熟练；瞄准：自身；冷却：45s
- 效果：法师的身体如死骨般坚硬：可以替其承受接下来六十点的伤害。
- 结算：Hediff(hediff=MO_Death_BoneArmor, duration=60, byLevel=true)

#### **恐惧**（dread）`MO_Spell_Death_Dread`
- 路径：Souls；阶位：熟练；瞄准：方向；射程：7；长度：7；冷却：20s
- 效果：黑烟在法师面前喷涌而出：吸入烟尘的人会被恐惧攫住，可能崩溃逃走。
- 结算：Sweep(angle=70, damage=3, damageDef=MO_Death, onHit=)

### 第 6 层

#### **收割**（reap）`MO_Spell_Death_Reap`
- 路径：Reaper；阶位：精通；瞄准：目标；射程：1.5；施法：0.35s；冷却：8s；近身施放
- 效果：徒手劈出一记，终结濒死之人。
- 结算：Strike(damage=24, damageDef=Cut, armorPenetration=0.35, onHit=)

#### **复生**（arise）`MO_Spell_Death_Arise`
- 路径：Arise；阶位：精通；瞄准：目标；射程：16；冷却：30s
- 效果：被法师杀死的人会重新站起，永久成为其麾下士兵：带着生前所学，以及手中的武器。
- 结算：Raise(bound=true, killedOnly=true)

#### **死亡脉动**（death pulse）`MO_Spell_Death_DeathPulse`
- 路径：Ankhseram；阶位：精通；瞄准：自身；冷却：20s
- 效果：死亡的一记搏动自法师身上荡开：五格内的所有人皆受冲击，植物随之枯萎。
- 结算：Burst(radius=5, damage=16, damageDef=MO_Death, spareCaster=true)；ClearPlants(radius=5, wildOnly=false)

#### **灵魂牢笼**（soul cage）`MO_Spell_Death_SoulCage`
- 路径：Souls；阶位：精通；瞄准：目标/Enemies；射程：22；冷却：30s
- 效果：以灵魂围成一座牢笼，困住一名敌人：若牢笼持续期间其人死亡，其灵魂将以两倍之数归法师所有，而其躯体随之消散。
- 结算：Hediff(hediff=MO_Death_SoulCaged, duration=30, byLevel=true)

### 第 7 层

#### **鬼门关**（death's door）`MO_Spell_Death_DeathsDoor`
- 路径：Undeath；阶位：精通；瞄准：自身；冷却：180s
- 效果：两分钟内，本会将法师击倒的致命一击无法得逞。
- 结算：Hediff(hediff=MO_Death_DeathsDoor, duration=120, byLevel=true)

### 第 8 层

#### **巫妖形态**（lich form）`MO_Spell_Death_LichForm`
- 路径：Undeath；阶位：圣者；瞄准：自身；冷却：240s
- 效果：两分钟内，法师成为一具不肯倒下的死物：没有疼痛，不会流血，法力恢复速度翻倍，且其走过之处草木尽枯。
- 结算：Hediff(hediff=MO_Death_LichForm, duration=120, byLevel=true)

### 第 9 层

#### **死刑宣判**（death sentence）`MO_Spell_Death_DeathSentence`
- 路径：Reaper；阶位：圣者；瞄准：目标/Enemies；射程：24；冷却：45s
- 效果：对人宣判死刑：一分钟内，当其健康值降至一半或以下的那一刻，即会死亡。
- 结算：Hediff(hediff=MO_Death_Sentenced, duration=60, byLevel=true)

#### **影垒**（shadow keep）`MO_Spell_Death_ShadowKeep`
- 路径：Arise；阶位：圣者
- 效果：法师的士兵可以被收入其影子之中休整疗伤，并可随时从影中召唤到法师身边。若有士兵在影外死亡，则将从影中永久消失。

#### **疫散**（contagion）`MO_Spell_Death_Contagion`
- 路径：Ankhseram；阶位：圣者；瞄准：目标/Enemies；射程：24；冷却：40s
- 效果：一种会蔓延的死亡：它侵蚀被施予者，并跳向站在其附近的人。
- 结算：Hediff(hediff=MO_Death_Contagion, duration=30, byLevel=true)

#### **塔纳托斯**（thanatos）`MO_Spell_Death_Thanatos`
- 路径：Souls；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一位塔纳托斯。死亡之显形：它向召唤者的敌人掷出死亡之球。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回死亡。
- 结算：Summon(kind=MO_Summon_Thanatos, count=1, duration=60, casts=MO_Spell_Death_DeathOrb, detect=14, interval=2.5)

### 第 10 层

#### **命匣**（phylactery）`MO_Spell_Death_Phylactery`
- 路径：Undeath；阶位：王；瞄准：自身；冷却：600s
- 效果：法师将自己的灵魂分离保存：若在其死亡时命匣尚存，便能自黑水中完好归来。仅限一次。
- 结算：Hediff(hediff=MO_Death_Phylactery, duration=300, byLevel=true)

### 第 11 层

#### **死神形态**（reaper's form）`MO_Spell_Death_ReapersForm`
- 路径：Reaper；阶位：王；瞄准：自身；冷却：120s
- 效果：一分钟内，法师化为前来收魂的死亡本身：更加迅捷，徒手攻击更致命，无视疼痛，且每夺取一条性命，就获得一枚灵魂归其所有。
- 结算：Hediff(hediff=MO_Death_ReaperForm, duration=60, byLevel=true, severityByLevel=true)

#### **换位**（exchange）`MO_Spell_Death_Exchange`
- 路径：Arise；阶位：王；瞄准：目标/Allies；射程：30；冷却：20s；无视视野
- 效果：法师与自己的一名士兵在一缕黑烟间互换位置。
- 结算：Teleport(swap=true, delay=0)

#### **黑波**（black wave）`MO_Spell_Death_BlackWave`
- 路径：Ankhseram；阶位：王；瞄准：方向；射程：26；长度：26；冷却：60s
- 效果：一面黑烟之墙从法师处翻涌到其视线尽头，带走沿途一切事物的生命。
- 结算：Sweep(width=4, enemiesOnly=false, damage=34, damageDef=MO_Death, stagger=1.5)；ClearPlants(radius=3, wildOnly=false)

#### **灵魂爆发**（soul burst）`MO_Spell_Death_SoulBurst`
- 路径：Souls；阶位：王；瞄准：地点；射程：28；冷却：45s
- 效果：法师持有的所有灵魂被掷向同一地点，并在那里炸裂开来。
- 结算：SoulBurst(radius=4, damage=20, perSoul=15)

### 第 13 层

#### **王者领域**（monarch's domain）`MO_Spell_Death_MonarchsDomain`
- 路径：Arise；阶位：皇；瞄准：自身；冷却：120s
- 效果：法师周围八格的区域在半分钟内归其统治：其中己方所有的人打击更重、移动更快、感觉不到疼痛。
- 结算：Zone(radius=8, duration=30, hediff=MO_Death_Dominion, severity=1, alliesOnly=true, includeCaster=true)

### 第 14 层

#### **阴郁收割**（grim harvest）`MO_Spell_Death_GrimHarvest`
- 路径：Reaper；阶位：皇；瞄准：自身；长度：4.5；冷却：60s
- 效果：镰刀绕法师扫出完整一周：四格半范围内的每个敌人都会被割伤，而被这记挥斩留在濒死状态的人会就此死亡。
- 结算：Sweep(angle=360, damage=30, damageDef=Cut, armorPenetration=0.4, stagger=1, onHit=)

#### **军团**（legion）`MO_Spell_Death_Legion`
- 路径：Arise；阶位：神；瞄准：自身；冷却：1800s
- 效果：地图上的每一具尸体都会站起来为法师而战，直到下一个黎明；在法术持续期间倒下的人也会随之站起。
- 结算：Legion

#### **安克瑟拉姆**（ankhseram）`MO_Spell_Death_Ankhseram`
- 路径：Ankhseram；阶位：神；瞄准：自身；冷却：3600s
- 效果：神之诅咒倾泻而出：法师周围二十格内的一切活物尽数死去，无论敌我。随后诅咒归于法师自身。
- 结算：DeathWave(radius=20, spread=2.6)

#### **安魂曲**（requiem）`MO_Spell_Death_Requiem`
- 路径：Souls；阶位：皇；瞄准：自身；冷却：120s
- 效果：钟鸣三响，法师视野中的每个敌人都会在原地受到冲击。
- 结算：Requiem(radius=40, damage=45)

### 领域（Domain）

#### **法力领域：死灵之城**（Mana Domain: Necropolis）`MO_Spell_Death_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：死亡系法术的巅峰：法师的法力化作死灵之城，铺展周身、随其同行。在其中，他们每一记死亡系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，且在领域内死去的敌人会为法师起身作战，直到领域结束。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 土（Earth）<a id="earth"></a>

### 第 1 层

#### **卵石鼹**（pebble mole）`MO_Spell_Earth_SandBlast`
- 路径：堡垒；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：向目标地点召唤一只卵石鼹。一只卵石般的小鼹，会向召唤者的敌人弹射石弹。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_PebbleMole, count=1, duration=60, casts=MO_Spell_Earth_StoneBullet, detect=14, interval=4)

#### **岩弹**（stone bullet）`MO_Spell_Earth_StoneBullet`
- 路径：震裂；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：2s
- 效果：一块磨尖的岩石，全力掷向单一目标。震颤之路的第一记法术。
- 结算：Strike(damage=11, damageDef=Stab, armorPenetration=0.45, stagger=0.5)

### 第 2 层

#### **陶土犬**（clay hound）`MO_Spell_Earth_ClayHound`
- 路径：魔像；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：向目标地点召唤一只陶土犬。一只烧陶质地的结实猎犬，守护着召唤者。它会跟随召唤者并肩作战75秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_ClayHound, count=1, duration=75)

#### **开凿**（excavate）`MO_Spell_Earth_Excavate`
- 路径：沃土；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：一面岩壁崩解成满地碎石。
- 结算：Mine(radius=0.9, yield=0.5)

### 第 3 层

#### **翻耕**（till）`MO_Spell_Earth_Till`
- 路径：沃土；阶位：学徒；瞄准：地点；射程：14；冷却：3s
- 效果：一片地面翻开道道犁沟，随时可以播种。
- 结算：ClearPlants(radius=2, wildOnly=true)

#### **巨石**（boulder）`MO_Spell_Earth_Boulder`
- 路径：震裂；阶位：熟练；瞄准：地点；射程：22；冷却：6s
- 效果：一块成人大小的巨岩掷出，在落点碎裂，留下一个坑洞。
- 结算：Burst(radius=1.6, damage=20, damageDef=Blunt, armorPenetration=0.45, stagger=1.5)

### 第 4 层

#### **泥沼**（quagmire）`MO_Spell_Earth_Quagmire`
- 路径：堡垒；阶位：熟练；瞄准：地点；射程：16；冷却：10s
- 效果：一片地面化作泥沼：走进去的人会陷到膝部，就地蹚行。
- 结算：Zone(radius=2, duration=20, interval=0.5, hediff=MO_Earth_Mired, severity=0.5)

#### **石之臂铠**（stone gauntlet）`MO_Spell_Earth_StoneGauntlet`
- 路径：魔像；阶位：熟练；瞄准：目标；射程：1.5；施法：0.5s；冷却：8s；近身施放
- 效果：岩石扣上法师的手臂，凝成一颗成人胸膛大小的石拳。他们上前缠斗，将石拳后拉蓄势，再一拳贯过对方：一记缓慢而沉重的打击。
- 结算：Strike(damage=30, damageDef=Blunt, armorPenetration=0.4, stun=1.5)；Knockback(distance=3, wallStun=1.5)

#### **石皮**（stoneskin）`MO_Spell_Earth_Stoneskin`
- 路径：魔像；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：岩石覆上盟友之身，化作护甲。
- 结算：Hediff(hediff=MO_Earth_Stoneskin, duration=60, severityByLevel=true)

### 第 5 层

#### **补石**（mend stone）`MO_Spell_Earth_MendStone`
- 路径：沃土；阶位：熟练；瞄准：地点；射程：14；冷却：10s
- 效果：墙上的裂缝弥合如初。
- 结算：Repair(radius=2, amount=120, buildings=true, stuff=Stony, naturalRock=true, things=)

#### **石牙**（stone fangs）`MO_Spell_Earth_StoneFangs`
- 路径：震裂；阶位：精通；瞄准：方向；射程：22；长度：22；冷却：12s
- 效果：有物在地下直奔目标而去，沿途把一根根石牙顶出地面。
- 结算：Strike(damage=18, damageDef=Stab, armorPenetration=0.5, stagger=2)

### 第 6 层

#### **石墙**（stone wall）`MO_Spell_Earth_StoneWall`
- 路径：堡垒；阶位：精通；瞄准：线段；射程：18；长度：9；冷却：20s
- 效果：在施术者视线方向横亘起一面石板之墙。
- 结算：Zone(shape=Line, duration=3, interval=2, perCell=true, stagger=0.02)；Wall(shape=Line, duration=30)

### 第 7 层

#### **石峰**（stone spire）`MO_Spell_Earth_StoneSpire`
- 路径：震裂；阶位：圣者；瞄准：地点；射程：24；冷却：15s
- 效果：目标处的地面裂开，一根七格高的石峰自裂缝中被顶了上去。
- 结算：Burst(radius=1.6, damage=55, damageDef=Stab, armorPenetration=0.7, stun=1.5)

#### **岩甲虫**（rock beetle）`MO_Spell_Earth_Bulwark`
- 路径：魔像；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：向目标地点召唤一只岩甲虫。一只背负巨岩硬壳的甲虫：替召唤者承受攻击。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_RockBeetle, count=1, duration=90)

### 第 8 层

#### **肥沃之地**（fertile ground）`MO_Spell_Earth_FertileGround`
- 路径：沃土；阶位：精通；瞄准：地点；射程：14；冷却：120s
- 效果：一片土地变得黝黑丰饶，生长其中的作物长得更快。
- 结算：Terrain(terrain=SoilRich, radius=2, duration=15000, onlySoil=true)

#### **沙暴**（sandstorm）`MO_Spell_Earth_Sandstorm`
- 路径：堡垒；阶位：圣者；瞄准：地点；射程：22；冷却：45s
- 效果：一片空气化作沙尘的区域：令人目盲、磨损皮肉，并使光线昏暗。
- 结算：Zone(radius=5, duration=30, interval=1, damage=2, damageDef=Scratch, hediff=MO_Earth_Sandblind, severity=0.5)；Smoke(radius=5)

### 第 9 层

#### **石之庇所**（stone shelter）`MO_Spell_Earth_StoneShelter`
- 路径：沃土；阶位：圣者；瞄准：地点；射程：16；冷却：120s
- 效果：围着目标地点，四面石墙自地面升起，并留出一道门。
- 结算：Wall(shape=Room, radius=2, roof=true, duration=1000)

#### **蛇怪**（basilisk）`MO_Spell_Earth_Fissure`
- 路径：震裂；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：向目标地点召唤一条蛇怪。一条石鳞长蜥，咬击可眩晕。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_Basilisk, count=1, duration=90)

#### **魔像**（golem）`MO_Spell_Earth_Golem`
- 路径：魔像；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一尊魔像。岩石之魂：向召唤者的敌人投掷巨石，并把敌人引向自身。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_Golem, count=1, duration=60, casts=MO_Spell_Earth_Boulder, detect=14, interval=4)

### 第 10 层

#### **地震**（earthquake）`MO_Spell_Earth_Earthquake`
- 路径：堡垒；阶位：王；瞄准：地点；射程：26；引导≤12s；冷却：90s
- 效果：十格地面碎裂成板块，在施术者持续引导期间不断翻腾起伏。
- 结算：Zone(radius=5, bound=true, interval=0.5, hediff=MO_Earth_Quaking, severity=0.5)；Barrage(bound=true, radius=5, interval=0.5, seek=0.5, effects=)

### 第 11 层

#### **石躯**（stone form）`MO_Spell_Earth_StoneForm`
- 路径：魔像；阶位：王；瞄准：自身；施法：0s；冷却：120s
- 效果：法师化作一块任何东西都无法砸开的巨岩，随后破岩而出。
- 结算：Hediff(hediff=MO_Earth_StoneForm, duration=3.4)；Burst(radius=2.2, damage=30, damageDef=Blunt, armorPenetration=0.3, spareCaster=true, stagger=1)

### 第 12 层

#### **峭壁犀**（crag rhino）`MO_Spell_Earth_CrushingWeight`
- 路径：震裂；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：向目标地点召唤一头峭壁犀。一头由嶙峋巨岩凝成的巨犀，冲撞可撞穿召唤者的敌人。它会跟随召唤者并肩作战100秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_CragRhino, count=1, duration=100)

### 第 13 层

#### **破世者**（worldbreaker）`MO_Spell_Earth_Worldbreaker`
- 路径：震裂；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：大地被掀起一弯石月，而这弯石月将坠向目标。
- 结算：Burst(radius=12, damage=250, damageDef=Blunt, armorPenetration=1, stun=3)；Terrain(terrain=Gravel, radius=5, skipWater=true)

#### **擎山龟**（atlas tortoise）`MO_Spell_Earth_AtlasTortoise`
- 路径：魔像；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：向目标地点召唤一只擎山龟。一只背负山岳的巨龟：召唤者的敌人脚下石笋迸发。它会跟随召唤者并肩作战120秒，时限已到或被击倒时，它会化回岩石。
- 结算：Summon(kind=MO_Summon_AtlasTortoise, count=1, duration=120, casts=MO_Spell_Earth_StoneSpire, detect=14, interval=6)

### 领域（Domain）

#### **法力领域：盘古大陆**（Mana Domain: Pangaea）`MO_Spell_Earth_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：土系法术的巅峰：法师的法力化作盘古大陆，铺展周身、随其同行。在其中，他们每一记土系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，法师一方如披岩甲。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 爆（Explosion）<a id="explosion"></a>

### 第 1 层

#### **爆珠**（blast bead）`MO_Spell_Explosion_BlastBead`
- 路径：引爆；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：2.5s
- 效果：一颗压缩火焰凝成的爆珠掷向单一目标，在落点炸开。引爆之路的第一记法术。
- 结算：Burst(radius=1.5, damage=18, damageDef=Bomb, armorPenetration=0.3, ignite=0.12, spareCaster=true)

#### **爆裂指虎**（blast knuckle）`MO_Spell_Explosion_BlastKnuckle`
- 路径：新星；阶位：学徒；瞄准：目标；射程：1.5；长度：2.2；施法：0.3s；冷却：7s；近身施放
- 效果：法师指节上缚着装药近身接敌，一触即炸。爆燃向前贯去，穿过被击中的人以及站在其身后的人；法师本人则被气浪震退一步。
- 结算：Strike(damage=20, damageDef=Bomb, armorPenetration=0.3)；Sweep(angle=70, damage=10, damageDef=Bomb, enemiesOnly=false)；Knockback(distance=4, wallStun=1.5, recoil=1)

### 第 2 层

#### **黏着装药**（sticky charge）`MO_Spell_Explosion_StickyCharge`
- 路径：炸药；阶位：学徒；瞄准：目标/Enemies；射程：18；冷却：4s
- 效果：一枚芒刺般的装药掷上目标；它闪烁得越来越快，随即在对方身上炸开。
- 结算：Strike(damage=24, damageDef=Bomb, armorPenetration=0.3, stagger=1.2)；Knockback(distance=2, wallStun=0.5)

### 第 3 层

#### **烟花**（firework）`MO_Spell_Explosion_Firework`
- 路径：爆破；阶位：学徒；瞄准：地点；射程：16；冷却：45s
- 效果：一枚光之火箭在殖民地上空炸绽成朵朵花火。只为欢乐。
- 结算：Thought(thought=MO_Explosion_Fireworks, radius=30, joy=0.25)

#### **爆燃步**（blast step）`MO_Spell_Explosion_BlastStep`
- 路径：新星；阶位：熟练；瞄准：地点；射程：14；施法：0.3s；冷却：10s；位移落点
- 效果：法师在身后引发爆燃，借势被抛向目标地点。
- 结算：Burst(radius=1.8, damage=18, damageDef=Bomb, armorPenetration=0.3, stagger=1, spareCaster=true)；Dash(damage=14, damageDef=Bomb, armorPenetration=0.3, ignite=0.15, stagger=0.6, trail=0.25)

### 第 4 层

#### **爆裂地雷**（blast mine）`MO_Spell_Explosion_BlastMine`
- 路径：炸药；阶位：熟练；瞄准：地点；射程：16；冷却：5s
- 效果：一枚埋入地下的装药；有人踏上去时，它把泥土与烈焰垂直抛向天空。
- 结算：Spawn(radius=1.8, trigger=1.5, duration=600, damage=45, damageDef=Bomb, limit=3)

#### **连环爆破**（chain blast）`MO_Spell_Explosion_ChainBlast`
- 路径：引爆；阶位：熟练；瞄准：方向；射程：18；长度：18；冷却：8s
- 效果：一根点亮的引信从双手延伸至目标，地面沿引信接连炸开。
- 结算：Sweep(width=2.2, damage=12, damageDef=Bomb, armorPenetration=0.3, stagger=0.6, enemiesOnly=false)；Burst(radius=2.4, damage=30, damageDef=Bomb, armorPenetration=0.4, stagger=1, spareCaster=true)

### 第 5 层

#### **采石装药**（quarry charge）`MO_Spell_Explosion_QuarryCharge`
- 路径：爆破；阶位：熟练；瞄准：地点；射程：14；冷却：8s
- 效果：将一片岩石劈成便于搬运的料块。
- 结算：Mine(radius=1.7, yield=1)

### 第 6 层

#### **起爆索**（detonation cord）`MO_Spell_Explosion_DetonationCord`
- 路径：炸药；阶位：精通；瞄准：地点；射程：18；冷却：18s
- 效果：一条火绳铺在施术者的瞄准线上：它从一端烧到另一端，地面在其身后接连炸起，化作一堵由爆炸连成的墙。
- 结算：Pattern(points=, lines=, damage=0, lineDamage=42, lineWidth=1.3, damageDef=Bomb, stun=0.8, enemiesOnly=false, buildings=true)

#### **内爆**（implosion）`MO_Spell_Explosion_Implosion`
- 路径：引爆；阶位：精通；瞄准：地点；射程：24；冷却：14s
- 效果：目标处的空气被压向一点，随后瞬间一并释放。
- 结算：Knockback(toward=Point, radius=6, distance=3.5)；Burst(radius=3, damage=55, damageDef=Bomb, armorPenetration=0.4, stagger=1.5, spareCaster=true)；Knockback(toward=Out, radius=3, distance=3, wallStun=1, enemiesOnly=false)

### 第 8 层

#### **破障**（breach）`MO_Spell_Explosion_Breach`
- 路径：爆破；阶位：精通；瞄准：地点；射程：12；冷却：12s
- 效果：一枚定向装药，在墙或门上炸出一个洞。
- 结算：Burst(radius=1.3, damage=140, damageDef=Bomb, armorPenetration=0.5, falloff=false, spareCaster=true)；Mine(radius=1, yield=0.5)

#### **点燃之雾**（ignition mist）`MO_Spell_Explosion_IgnitionMist`
- 路径：炸药；阶位：圣者；瞄准：地点；射程：22；引导≤6s；冷却：40s
- 效果：覆盖一片区域的绯红薄雾；施术者一声令下，整片雾气同时炸起。
- 结算：Zone(radius=3.2, bound=true, interval=0.5, hediff=MO_Explosion_Vapour, severity=0.4, enemiesOnly=true)；Burst(radius=3.2, damage=85, damageDef=Bomb, armorPenetration=0.5, stagger=1.5, ignite=0.3, groundFire=0.2, spareCaster=true, bonus=)

#### **集束星**（cluster star）`MO_Spell_Explosion_ClusterStar`
- 路径：引爆；阶位：圣者；瞄准：地点；射程：26；冷却：20s
- 效果：一枚爆壳在目标上方炸裂成六颗子雷，在其四周接连炸响。
- 结算：Barrage(radius=2.6, count=6, duration=0.25, seek=0.5, effects=)

### 第 9 层

#### **拆除**（demolition）`MO_Spell_Explosion_Demolition`
- 路径：爆破；阶位：圣者；瞄准：地点；射程：16；冷却：30s
- 效果：将一栋建筑夷为碎石与尘埃。
- 结算：Burst(radius=2.4, damage=260, damageDef=Bomb, armorPenetration=0.8, falloff=false, stagger=2, stun=1.5, spareCaster=true)

#### **轰炸**（bombardment）`MO_Spell_Explosion_Bombardment`
- 路径：炸药；阶位：王；瞄准：地点；射程：28；引导≤8s；冷却：50s；无视视野；需露天
- 效果：一轮轮火弹自天而降，砸向十二格地面，施术者持续引导多久便持续多久。
- 结算：Barrage(bound=true, radius=5.5, interval=0.3, seek=0.5, effects=)

#### **爆燃磷火**（blast wisp）`MO_Spell_Explosion_BlastWisp`
- 路径：新星；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只爆燃磷火。爆焰之魂：向召唤者的敌人抛出爆珠。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回爆焰。
- 结算：Summon(kind=MO_Summon_BlastWisp, count=1, duration=60, casts=MO_Spell_Explosion_BlastBead, detect=14, interval=3)

### 第 10 层

#### **法力炸弹**（mana bomb）`MO_Spell_Explosion_ManaBomb`
- 路径：引爆；阶位：王；瞄准：地点；射程：28；冷却：45s
- 效果：一颗被压得过紧的法力球悬停在目标上空，随后迸裂、炸散。
- 结算：Burst(radius=6, damage=150, damageDef=Bomb, armorPenetration=0.7, stagger=2, stun=1, groundFire=0.1, spareCaster=true)；Knockback(toward=Out, radius=6, distance=4, wallStun=1.5, enemiesOnly=false)

### 第 11 层

#### **爆心**（ground zero）`MO_Spell_Explosion_GroundZero`
- 路径：新星；阶位：王；瞄准：自身；冷却：60s
- 效果：法师一瞬间释放一切：一道火墙自其身侧奔涌而出，而法师仍立于烈焰正中。
- 结算：Burst(radius=5.5, damage=85, damageDef=Bomb, armorPenetration=0.5, falloff=false, stagger=1.5, groundFire=0.15, spareCaster=true)；Knockback(toward=Out, radius=5.5, distance=5, wallStun=1, enemiesOnly=false)

### 第 13 层

#### **连锁反应**（chain reaction）`MO_Spell_Explosion_ChainReaction`
- 路径：引爆；阶位：皇；瞄准：地点；射程：30；冷却：90s
- 效果：一场不停歇的爆燃：它顺着地面蔓延开去，所及之处尽数炸起。
- 结算：Burst(radius=3, damage=60, damageDef=Bomb, armorPenetration=0.5, stagger=1, spareCaster=true)；Barrage(radius=7, count=16, duration=3, seek=0.6, effects=)

### 第 14 层

#### **大灾变**（cataclysm）`MO_Spell_Explosion_Cataclysm`
- 路径：引爆；阶位：神；瞄准：地点；射程：36；冷却：600s；无视视野
- 效果：世界吸进一口气，然后呼出一场法师所能造出的最大爆炸。
- 结算：Burst(radius=15, damage=340, damageDef=Bomb, armorPenetration=1, stagger=4, stun=2.5, groundFire=0.2, spareCaster=true)；Knockback(toward=Out, radius=15, distance=6, wallStun=2, enemiesOnly=false)

### 领域（Domain）

#### **法力领域：灰烬之地**（Mana Domain: Ashlands）`MO_Spell_Explosion_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：爆焰系法术的巅峰：法师的法力化作灰烬之地，铺展周身、随其同行。在其中，他们每一记爆焰系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，领域内死去的敌人会随之爆裂。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 火（Fire）<a id="fire"></a>

### 第 1 层

#### **烬火镖**（ember bolt）`MO_Spell_Fire_EmberBolt`
- 路径：烈焰；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一支火焰飞镖掷向单一目标。烈焰之路的第一记法术。
- 结算：Strike(damage=12, armorPenetration=0.2, ignite=0.15)

#### **烬火之拳**（ember fist）`MO_Spell_Fire_EmberFist`
- 路径：灼痕；阶位：学徒；瞄准：目标；射程：1.5；施法：0.3s；冷却：3s；近身施放
- 效果：法师近身接敌，将一支火焰之拳轰进对方体内。
- 结算：Strike(damage=16, armorPenetration=0.25, ignite=0.35, stagger=1.5)

### 第 2 层

#### **火焰喷涌**（flame spray）`MO_Spell_Fire_FlameSpray`
- 路径：余烬；阶位：学徒；瞄准：方向；射程：7；长度：7；引导≤2.5s；冷却：3s
- 效果：施法者身前喷出一股烈焰，持续引导多久便喷涌多久。
- 结算：Cone(angle=50, interval=0.2, damage=2.5, groundFire=0.1)

### 第 3 层

#### **点燃**（kindle）`MO_Spell_Fire_Kindle`
- 路径：炉火；阶位：学徒；瞄准：地点；射程：16；冷却：1s
- 效果：在目标地点生起一团火。
- 结算：Ignite(size=0.5, fuel=20)

#### **火球**（fireball）`MO_Spell_Fire_Fireball`
- 路径：烈焰；阶位：熟练；瞄准：地点；射程：22；冷却：4s
- 效果：一团火球，在落点炸开。
- 结算：Burst(radius=1.9, damage=25, armorPenetration=0.3)

#### **火焰斩**（flame slash）`MO_Spell_Fire_FlameSlash`
- 路径：灼痕；阶位：熟练；瞄准：目标；射程：1.5；长度：2.5；施法：0.3s；冷却：6s；需Slashing武器；近身施放
- 效果：法师近身接敌，以火焰之刃横斩身前的一切。需以刃施展：需手持一把可砍劈的近战武器。
- 结算：Sweep(angle=130, damage=18, armorPenetration=0.3, ignite=0.3)

#### **升阳**（rising sun）`MO_Spell_Fire_RisingSun`
- 路径：灼痕；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：7s；近身施放
- 效果：法师近身接敌，一记重击自下而上将目标击穿：一轮烈阳自其脚下的大地升起，对手随之被震晕。
- 结算：Strike(damage=22, armorPenetration=0.3, ignite=0.3, stun=1)

### 第 4 层

#### **熄火**（snuff）`MO_Spell_Fire_Snuff`
- 路径：炉火；阶位：学徒；瞄准：地点；射程：18；冷却：2s
- 效果：扑灭一片区域内的火焰。
- 结算：Extinguish(radius=4)

#### **烬火地雷**（cinder mine）`MO_Spell_Fire_CinderMine`
- 路径：余烬；阶位：熟练；瞄准：地点；射程：16；冷却：2s
- 效果：写在地上的符文，敌人踏上或紧贴其旁时便爆燃成火。
- 结算：Spawn(radius=1.9, trigger=1.5, duration=600, damage=30, limit=3)

#### **燃烧烙印**（burning brand）`MO_Spell_Fire_BurningBrand`
- 路径：凤凰；阶位：熟练；瞄准：目标/Allies；射程：12；冷却：10s
- 效果：点燃一名盟友的武器。
- 结算：Hediff(hediff=MO_Fire_BurningBrand, duration=60)

### 第 5 层

#### **炉火之光**（hearthlight）`MO_Spell_Fire_Hearthlight`
- 路径：炉火；阶位：熟练；瞄准：地点；射程：12；冷却：5s
- 效果：悬起一枚温暖的火种，为房间照明、供暖。
- 结算：Spawn(duration=250, limit=2)

#### **炎枪**（flame lance）`MO_Spell_Fire_FlameLance`
- 路径：烈焰；阶位：精通；瞄准：方向；射程：22；长度：22；引导≤3s；冷却：8s
- 效果：一道火焰光束从施法者射向目标，烧尽光路上的一切。
- 结算：Beam(interval=0.2, pulse=1, damage=7, armorPenetration=0.6, groundFire=0.03)

#### **灼热突刺**（searing thrust）`MO_Spell_Fire_SearingThrust`
- 路径：灼痕；阶位：精通；瞄准：目标；射程：1.5；长度：3.6；施法：0.3s；冷却：7s；需Piercing武器；近身施放
- 效果：法师近身接敌，一道火焰之枪沿武器刺出，贯穿目标以及站在其身后的人。需以锐器施展：需手持一把可刺击的近战武器。
- 结算：Sweep(angle=18, damage=26, armorPenetration=0.7, ignite=0.25)

#### **百烬**（hundred embers）`MO_Spell_Fire_HundredEmbers`
- 路径：灼痕；阶位：精通；瞄准：目标；射程：1.5；施法：0.3s；引导≤1.5s；冷却：9s；近身施放
- 效果：法师近身接敌，以数不清的速度一遍又一遍击打对手，能撑多久便打多久。
- 结算：Flurry(interval=0.2, damage=4.5, armorPenetration=0.2, ignite=0.1)

#### **内焰熔炉**（inner furnace）`MO_Spell_Fire_InnerFurnace`
- 路径：灼痕；阶位：精通；瞄准：自身；冷却：90s
- 效果：法师将自己如熔炉般鼓动起来：一段时间内他们更快、更强壮、也更难被击中。
- 结算：Hediff(hediff=MO_Fire_InnerFurnace, duration=40, severityByLevel=true)

### 第 6 层

#### **火墙**（wall of fire）`MO_Spell_Fire_WallOfFire`
- 路径：余烬；阶位：精通；瞄准：线段；射程：18；长度：9；冷却：20s
- 效果：一道横贯施法者视线的火焰之墙。
- 结算：Zone(shape=Line, duration=20, interval=0.5, damage=6, perCell=true, stagger=0.05)

#### **火焰斗篷**（flame cloak）`MO_Spell_Fire_FlameCloak`
- 路径：凤凰；阶位：精通；瞄准：自身；冷却：60s
- 效果：用盘旋的火焰裹住施法者。
- 结算：Hediff(hediff=MO_Fire_FlameCloak, duration=45)

### 第 7 层

#### **烧灼止血**（cauterize）`MO_Spell_Fire_Cauterize`
- 路径：炉火；阶位：精通；瞄准：目标/Allies；射程：6；冷却：10s
- 效果：烧灼伤口，使其闭合。
- 结算：Cauterize(quality=0.5, burn=4)

#### **火柱**（flame pillar）`MO_Spell_Fire_FlamePillar`
- 路径：烈焰；阶位：圣者；瞄准：地点；射程：24；冷却：12s
- 效果：目标处的地面灼热开裂，随后一根火柱自裂缝喷涌而出。
- 结算：Burst(radius=2.5, damage=70, armorPenetration=0.5)

#### **火焰旋斩**（whirl of flame）`MO_Spell_Fire_WhirlOfFlame`
- 路径：灼痕；阶位：圣者；瞄准：目标；射程：1.5；长度：2.4；施法：0.3s；冷却：10s；需Slashing武器；近身施放
- 效果：法师近身接敌，火焰之刃绕身一整圈：周围每个敌人都会被斩中。需以刃施展：需手持一把可砍劈的近战武器。
- 结算：Sweep(angle=360, damage=24, armorPenetration=0.3, ignite=0.3, stagger=1)

#### **新月斩波**（crescent wave）`MO_Spell_Fire_CrescentWave`
- 路径：灼痕；阶位：圣者；瞄准：方向；射程：16；长度：16；施法：0.4s；冷却：9s；需Slashing武器
- 效果：法师划破空气，一道刀光脱刃而出：一弯火焰新月飞掠而去，穿透最先遭遇的几个敌人。需以刃施展：需手持一把可砍劈的近战武器。
- 结算：Strike(damage=22, armorPenetration=0.35, ignite=0.3)

#### **聚心之焰**（rallying flame）`MO_Spell_Fire_RallyingFlame`
- 路径：灼痕；阶位：圣者；瞄准：自身；冷却：120s
- 效果：法师竖起一面火焰军旗。周身所有己方人员都从中燃起火力：更快、更强、更沉稳。
- 结算：Hediff(hediff=MO_Fire_Rallied, radius=7, duration=30, severityByLevel=true)

### 第 8 层

#### **热雾**（heat haze）`MO_Spell_Fire_HeatHaze`
- 路径：余烬；阶位：圣者；瞄准：地点；射程：22；冷却：40s
- 效果：一片空气本身都在灼烧的区域：没有明焰，唯有热浪。
- 结算：Zone(hediff=Heatstroke, radius=6, duration=30, interval=1, severity=0.015)

#### **火蝾螈**（salamander）`MO_Spell_Fire_Salamander`
- 路径：凤凰；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只火蝾螈。火焰之魂：它会向召唤者的敌人掷出火球。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回火焰。
- 结算：Summon(kind=MO_Summon_Salamander, count=1, duration=60, casts=MO_Spell_Fire_Fireball, detect=14, interval=3)

### 第 9 层

#### **净化之焰**（purifying flame）`MO_Spell_Fire_PurifyingFlame`
- 路径：炉火；阶位：圣者；瞄准：自身；冷却：30s
- 效果：一簇温和的火焰，烧去施法者周围的污秽与疾病。
- 结算：Purge(radius=5)

#### **火流星**（meteor）`MO_Spell_Fire_Meteor`
- 路径：烈焰；阶位：王；瞄准：地点；射程：28；冷却：30s；无视视野；需露天
- 效果：一颗燃烧的巨石从天而降，砸向目标。
- 结算：Burst(radius=5, damage=110, armorPenetration=0.8, groundFire=0.3)

#### **火焰风暴**（firestorm）`MO_Spell_Fire_Firestorm`
- 路径：余烬；阶位：王；瞄准：地点；射程：26；引导≤25s；冷却：60s
- 效果：一场火之风暴，火龙卷在其间行走肆虐，施法者引导多久便持续多久。
- 结算：Zone(radius=7, bound=true, interval=0.5, damage=9)

#### **烈焰疾冲**（blazing dash）`MO_Spell_Fire_BlazingDash`
- 路径：灼痕；阶位：王；瞄准：地点；射程：12；施法：0.3s；冷却：14s；位移落点
- 效果：法师从原地消失，出现在另一处：两点连线上的每个敌人都被灼伤，这条线本身更是燃起了火。
- 结算：Dash(damage=28, armorPenetration=0.3, ignite=0.5, stagger=1, trail=0.7)

### 第 10 层

#### **日光之枪**（sun lance）`MO_Spell_Fire_SunLance`
- 路径：烈焰；阶位：皇；瞄准：地点；射程：28；引导≤10s；冷却：45s
- 效果：一道阳光之柱，只要施法者持续引导，便始终钉在目标上。
- 结算：Lance(radius=1.5, interval=0.25, damage=14, armorPenetration=0.6, groundFire=0.15)

#### **凤凰重生**（phoenix rebirth）`MO_Spell_Fire_PhoenixRebirth`
- 路径：凤凰；阶位：王；瞄准：自身；冷却：300s
- 效果：一只凤凰在法师身上栖停一段时间。若在它守候期间法师身亡，法师会烧成灰烬，再从余烬中完好如初地重生。它只应答一次。
- 结算：Hediff(hediff=MO_Fire_PhoenixRebirth, duration=120, byLevel=true)

### 第 11 层

#### **坠星**（falling star）`MO_Spell_Fire_FallingStar`
- 路径：灼痕；阶位：皇；瞄准：地点；射程：18；施法：0.5s；冷却：30s；位移落点；无视视野；需露天
- 效果：法师跃起，再如一颗星砸落：落点处大地被烙上深印，周围的一切皆被震荡爆碎。
- 结算：Leap；Burst(radius=3.2, damage=55, armorPenetration=0.5, spareCaster=true)

### 第 12 层

#### **坠日**（fallen sun）`MO_Spell_Fire_FallenSun`
- 路径：烈焰；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一轮烈日坠向目标。十二格内的一切尽数焚烧。
- 结算：BreakRoof(radius=6)；Burst(radius=12, damage=280, armorPenetration=1, groundFire=0.4)

### 领域（Domain）

#### **法力领域：狱火**（Mana Domain: Hell）`MO_Spell_Fire_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：火焰系法术的巅峰：法师的法力化作狱火，铺展周身、随其同行。在其中，他们每一记火焰系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，领域内的敌人会被闷烧，而法师一方不会被灼伤。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 冰（Ice）<a id="ice"></a>

### 第 1 层

#### **冰锥**（ice shard）`MO_Spell_Ice_IceShard`
- 路径：冰川；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一片冰晶掷向单一目标。冰川之路的第一记法术。
- 结算：Strike(damage=9, damageDef=Stab, armorPenetration=0.15, onHit=)

#### **冰面**（ice sheet）`MO_Spell_Ice_IceSheet`
- 路径：白霜；阶位：学徒；瞄准：地点；射程：18；冷却：5s
- 效果：将地面冻结成冰。凡踏过其上者都会滑倒。
- 结算：Terrain(terrain=Ice, radius=1.5, duration=20, skipWater=true)；Zone(radius=1.5, duration=20, interval=2, damage=1, damageDef=Stun)

### 第 2 层

#### **冰封保存**（preserve）`MO_Spell_Ice_Preserve`
- 路径：寒霜；阶位：学徒；瞄准：地点；射程：12；冷却：5s
- 效果：将食物、尸体或任何会腐坏的东西封入冰壳。它便能保存下来。
- 结算：Preserve(radius=1.5, duration=300)

#### **雪狐**（snow fox）`MO_Spell_Ice_Chill`
- 路径：寒霜；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：向目标地点召唤一只雪狐。一只由紧实雪块做成的狐狸，会投掷冰晶。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_SnowFox, count=1, duration=60, casts=MO_Spell_Ice_IceShard, detect=14, interval=5)

### 第 4 层

#### **冰块**（ice block）`MO_Spell_Ice_IceBlock`
- 路径：寒霜；阶位：熟练；瞄准：地点；射程：14；冷却：20s
- 效果：从地里长出一块透明冰：可以用来搭建，也可以让房间保持低温。
- 结算：Wall(shape=Across, length=1, duration=1000)

#### **冰镜**（ice mirror）`MO_Spell_Ice_IceMirror`
- 路径：浮冰；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：一片透明的冰立在一名盟友身前，挡下下一次射向他们的东西。
- 结算：Hediff(hediff=MO_Ice_IceMirror, duration=60)

#### **霜狼**（frost wolf）`MO_Spell_Ice_FrostLance`
- 路径：冰川；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：向目标地点召唤两只霜狼。两只协同狩猎的狼。它们会跟随召唤者并肩作战75秒，时限已到或被击倒时，它们会化回寒冰。
- 结算：Summon(kind=MO_Summon_FrostWolf, count=2, duration=75)

#### **霜缚**（frost bind）`MO_Spell_Ice_FrostBind`
- 路径：白霜；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：10s
- 效果：冰攀上目标的双腿，把他们钉在原地。
- 结算：Hediff(hediff=MO_Ice_FrostBind, duration=6, byLevel=true)

#### **冰握**（frozen grasp）`MO_Spell_Ice_FrozenGrasp`
- 路径：白霜；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：10s；近身施放
- 效果：法师伸手攥住某人，冰随之自掌心向四面八方涌出：对方被冰晶贯穿，遭冻结困住三秒。
- 结算：Strike(damage=8, damageDef=MO_Frost, stun=3, onHit=)

### 第 7 层

#### **霜桥**（frost bridge）`MO_Spell_Ice_FrostBridge`
- 路径：寒霜；阶位：精通；瞄准：地点；射程：18；冷却：30s
- 效果：将水面或沼泽冻结得足够坚固，可供行走和拖运重物。
- 结算：Terrain(terrain=Ice, radius=2.5, onlyWater=true, duration=300)

#### **冰甲**（ice armor）`MO_Spell_Ice_IceArmor`
- 路径：浮冰；阶位：精通；瞄准：自身；冷却：60s
- 效果：施术者身披冰甲：成片冰甲裹身，任何击中他们的人都会被冻得刺骨。
- 结算：Hediff(hediff=MO_Ice_IceArmor, duration=45, severityByLevel=true)

#### **冰川熊**（glacier bear）`MO_Spell_Ice_GlacialSpike`
- 路径：冰川；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：向目标地点召唤一只冰川熊。一头覆着冰川冰甲的沉稳重熊。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_GlacierBear, count=1, duration=90)

#### **冰墙**（ice wall）`MO_Spell_Ice_IceWall`
- 路径：白霜；阶位：精通；瞄准：线段；射程：18；长度：9；冷却：20s
- 效果：一道横贯施术者视线的冰墙，有两个人的高度。
- 结算：Zone(shape=Line, duration=3, interval=2, perCell=true, stagger=0.02)；Wall(shape=Line, duration=30)

### 第 9 层

#### **冰坠**（icefall）`MO_Spell_Ice_Icefall`
- 路径：冰川；阶位：圣者；瞄准：地点；射程：24；冷却：30s；需露天
- 效果：一根大树般的冰柱尖端朝下砸向目标。
- 结算：Burst(radius=1.9, damage=55, bonus=, damageDef=Blunt, armorPenetration=0.3, stun=1.5, onHit=)

### 第 10 层

#### **静滞**（stasis）`MO_Spell_Ice_Stasis`
- 路径：寒霜；阶位：圣者；瞄准：地点；射程：12；冷却：60s
- 效果：将濒死之人封入冰中。在被释放之前，其体内的一切都不会恶化。
- 结算：Hediff(hediff=MO_Ice_Stasis, duration=300, byLevel=true)

#### **喀俄涅**（chione）`MO_Spell_Ice_Chione`
- 路径：浮冰；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：向目标地点召唤一只喀俄涅。冰之精魂：向召唤者的敌人投掷冰晶。它会跟随召唤者并肩作战60秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_Chione, count=1, duration=60, casts=MO_Spell_Ice_IceShard, detect=14, interval=2.5)

#### **冰牢**（ice prison）`MO_Spell_Ice_IcePrison`
- 路径：白霜；阶位：圣者；瞄准：目标；射程：22；冷却：45s
- 效果：将目标封入一块透明的冰中。任何东西都够不着他们，他们也够不着任何东西。
- 结算：Hediff(hediff=MO_Ice_IcePrison, duration=8, byLevel=true)

### 第 11 层

#### **暴风雪**（blizzard）`MO_Spell_Ice_Blizzard`
- 路径：冰川；阶位：王；瞄准：地点；射程：26；引导≤12s；冷却：90s
- 效果：驱动的雪片与冰晶横扫九格地面，施术者引导多久便持续多久。
- 结算：Zone(radius=4.5, bound=true, interval=0.5, hediff=MO_Ice_Snowblind, severity=0.5, extinguish=true)；Zone(radius=4.5, bound=true, interval=2, damage=4, damageDef=MO_Frost, onHit=)

### 第 12 层

#### **冰路疾滑**（glissade）`MO_Spell_Ice_Glissade`
- 路径：浮冰；阶位：王；瞄准：地点；射程：18；施法：0.1s；冷却：20s；位移落点
- 效果：法师沿一条冰路滑行至目标地点，快得让眼睛都跟不上。
- 结算：Dash(trailTerrain=Ice, trailDuration=2, damage=10, damageDef=Blunt, stagger=1.5, onHit=)

#### **猛犸**（mammoth）`MO_Spell_Ice_Permafrost`
- 路径：白霜；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：向目标地点召唤一头猛犸。一头长着透明冰牙的长毛猛犸。它会跟随召唤者并肩作战90秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_Mammoth, count=1, duration=90)

### 第 13 层

#### **冰川突袭**（glacier rush）`MO_Spell_Ice_GlacierRush`
- 路径：冰川；阶位：皇；瞄准：方向；射程：24；长度：24；冷却：120s
- 效果：一声踏地，一道冰川在半秒内从施术者奔至目标，抵达时掀起一大块冰。
- 结算：Sweep(width=3, enemiesOnly=false, damage=45, bonus=, damageDef=Stab, armorPenetration=0.4, stagger=1, onHit=)；Burst(radius=3, damage=80, bonus=, damageDef=Blunt, armorPenetration=0.3, stun=2, onHit=)；Knockback(toward=Out, radius=3, distance=3, enemiesOnly=false, wallStun=1)

#### **霜龙**（frost wyrm）`MO_Spell_Ice_FrostWyrm`
- 路径：浮冰；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：向目标地点召唤一条霜龙。有翼冰龙：寒冰自天而落，砸向召唤者的敌人。它会跟随召唤者并肩作战100秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_FrostWyrm, count=1, duration=100, casts=MO_Spell_Ice_Icefall, detect=14, interval=5)

### 第 14 层

#### **寒冬狼**（winter wolf）`MO_Spell_Ice_WinterWolf`
- 路径：浮冰；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：向目标地点召唤一头寒冬狼。一头由雪与霜凝成的巨大狼，脚后跟拖着暴风雪。它会跟随召唤者并肩作战120秒，时限已到或被击倒时，它会化回寒冰。
- 结算：Summon(kind=MO_Summon_WinterWolf, count=1, duration=120, casts=MO_Spell_Ice_Icefall, detect=14, interval=4)

### 第 15 层

#### **绝对零度**（absolute zero）`MO_Spell_Ice_AbsoluteZero`
- 路径：冰川；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一切静止。一朵冰花在场上绽放，地面冻结成一片冰湖，随后这一切在同一瞬间碎裂。
- 结算：StopAll(radius=14, duration=5.5, projectiles=true)；Burst(radius=13, damage=180, bonus=, damageDef=MO_Frost, armorPenetration=0.5, spareCaster=true, onHit=)；Terrain(terrain=Ice, radius=13, onlyWater=true, duration=1000)；Condition(condition=ColdSnap, hours=24)

### 领域（Domain）

#### **法力领域：尼福尔海姆**（Mana Domain: Niflheim）`MO_Spell_Ice_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：冰系法术的巅峰：法师的法力化作尼福尔海姆，铺展周身、随其同行。在其中，他们每一记冰系法术都可在无视线的情况下命中领域内任何位置，施术与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，领域内敌人迟缓得几乎停下，部分还会被冻结。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 光（Light）<a id="light"></a>

### 第 1 层

#### **缝合**（mend）`MO_Spell_Light_Mend`
- 路径：恩典；阶位：学徒；瞄准：目标/Allies；射程：16；冷却：3s
- 效果：光的缎带把一道伤口合上。
- 结算：Heal(amount=14, tend=true, tendQuality=0.75, bloodLoss=0.05)

#### **光束**（light ray）`MO_Spell_Light_LightRay`
- 路径：光辉；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：从施法者手心到目标的一道光线，转瞬即至。光辉之途的第一道法术。
- 结算：Strike(damage=10, damageDef=Burn, armorPenetration=0.2)

### 第 2 层

#### **眩目**（dazzle）`MO_Spell_Light_Dazzle`
- 路径：光环；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：8s
- 效果：在目标面前炸开一团强光。他们会有好一阵子什么都看不见。
- 结算：Hediff(hediff=MO_Light_Blinded, duration=6, byLevel=true)

### 第 3 层

#### **灯笼**（lantern）`MO_Spell_Light_Lantern`
- 路径：恩典；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：在需要之处悬起一点光亮，能照亮那片地方数小时。
- 结算：Spawn(duration=250, limit=3)

#### **圣光长枪**（radiant lance）`MO_Spell_Light_RadiantLance`
- 路径：光辉；阶位：熟练；瞄准：目标/Enemies；射程：22；冷却：6s
- 效果：掷向单个目标的一杆光矛。
- 结算：Strike(damage=22, damageDef=Burn, armorPenetration=0.8, onHit=)

### 第 4 层

#### **祝福**（blessing）`MO_Spell_Light_Blessing`
- 路径：炽天使；阶位：熟练；瞄准：目标/Allies；射程：16；冷却：20s
- 效果：一道光环在盟友头顶张开，并一直伴随其身。
- 结算：Hediff(hediff=MO_Light_Blessed, duration=180, byLevel=true)

#### **光辉之刃**（radiant blade）`MO_Spell_Light_RadiantBlade`
- 路径：炽天使；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：6s；近身施放
- 效果：法师逼近对手，如执笔般以一道光的笔划穿过对方。在其存在的一瞬，它是一柄利刃，没有任何护甲能挡住它。
- 结算：Strike(damage=24, damageDef=Cut, armorPenetration=2)

#### **缚光**（binding light）`MO_Spell_Light_BindingLight`
- 路径：光环；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：15s
- 效果：三道光环收拢到目标身上，把他们定在原地。
- 结算：Hediff(hediff=MO_Light_Bound, duration=5, byLevel=true)

### 第 6 层

#### **光盾**（aegis）`MO_Spell_Light_Aegis`
- 路径：光环；阶位：精通；瞄准：线段；射程：18；长度：8；冷却：25s
- 效果：一面由光片组成的墙横在施法者视线前方。人能透过它看清，却没有东西能穿过去。
- 结算：Zone(shape=Line, duration=20, interval=2, perCell=true, stagger=0.05)；Wall(shape=Line, duration=20)

#### **裁决**（judgment）`MO_Spell_Light_Judgment`
- 路径：光辉；阶位：精通；瞄准：目标/Enemies；射程：24；冷却：14s
- 效果：一道光柱从极高处垂直落下，笼罩目标。
- 结算：Strike(damage=42, damageDef=Burn, armorPenetration=0.5, stun=1, onHit=)

### 第 7 层

#### **祝圣**（consecrate）`MO_Spell_Light_Consecrate`
- 路径：恩典；阶位：精通；瞄准：地点；射程：16；冷却：60s
- 效果：在地上绘一圈玫瑰花形的光纹。站在其上的人不受任何诅咒侵蚀，不洁之物也无法越过它。
- 结算：Zone(radius=3, duration=240, interval=1, hediff=MO_Light_Hallowed, severity=1, alliesOnly=true, includeCaster=true)；Zone(radius=3, duration=240, interval=1, hediff=MO_Light_Profaned, severity=1, enemiesOnly=true)

#### **光之翼**（wings of light）`MO_Spell_Light_WingsOfLight`
- 路径：炽天使；阶位：精通；瞄准：自身；冷却：60s
- 效果：施法者披上光之双翼，并肩而立的盟友都在翼荫之下受到庇护。
- 结算：Hediff(hediff=MO_Light_Winged, duration=45, byLevel=true)；Hediff(hediff=MO_Light_Sheltered, radius=4, duration=20)

### 第 8 层

#### **圣所**（sanctuary）`MO_Spell_Light_Sanctuary`
- 路径：光环；阶位：圣者；瞄准：地点；射程：20；引导≤10s；冷却：30s
- 效果：七格地面上的光之穹顶。只要施法者维持着它，穹下之物就安然无恙。
- 结算：Zone(radius=3.5, bound=true, interval=0.5, hediff=MO_Light_Sanctified, severity=1, alliesOnly=true, includeCaster=true)

### 第 9 层

#### **赫墨拉召唤**（hemera）`MO_Spell_Light_Hemera`
- 路径：炽天使；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位赫墨拉。光之精魂：为召唤者一方的伤者治愈伤口。它追随召唤者，并肩作战60秒，随后化回光明；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Hemera, count=1, duration=60, casts=MO_Spell_Light_Mend, allies=true, detect=12, interval=4)

#### **黎明之箭**（arrows of dawn）`MO_Spell_Light_ArrowsOfDawn`
- 路径：光辉；阶位：圣者；瞄准：地点；射程：24；冷却：20s
- 效果：目标上方开启一道光之门户，光箭从门中落下，每一支都划出各自的弧线。
- 结算：Barrage(radius=3.5, count=9, duration=0.7, seek=1, enemiesOnly=true, effects=)

### 第 10 层

#### **复生**（resurrection）`MO_Spell_Light_Resurrection`
- 路径：恩典；阶位：圣者；瞄准：地点；射程：12；冷却：3000s
- 效果：唤回刚刚死去的人。
- 结算：Resurrect(radius=2.5, maxAge=300, heal=true, price=MO_Light_Drained, priceDuration=250)

#### **棱晶牢笼**（prismatic cage）`MO_Spell_Light_PrismaticCage`
- 路径：光环；阶位：王；瞄准：地点；射程：26；冷却：60s
- 效果：六根光条，每一根都是棱镜的一种颜色，合拢在目标及其附近的一切周身。
- 结算：Wall(shape=Ring, radius=3, duration=15)

### 第 11 层

#### **光步**（lightstep）`MO_Spell_Light_Lightstep`
- 路径：炽天使；阶位：王；瞄准：地点；射程：18；施法：0.1s；冷却：12s；位移落点
- 效果：法师在一瞬间化作光，出现在别处。
- 结算：Teleport(delay=0.08)

#### **日爆**（sunburst）`MO_Spell_Light_Sunburst`
- 路径：光辉；阶位：王；瞄准：地点；射程：28；冷却：40s
- 效果：在目标上方凝出一枚小太阳，随后炸裂。
- 结算：Pattern(points=, radius=5, damage=75, damageDef=Burn)；Zone(radius=10, duration=1.2, interval=0.5, hediff=MO_Light_Blinded, severity=1, enemiesOnly=true)

### 第 13 层

#### **天罚之剑**（sword of heaven）`MO_Spell_Light_SwordOfHeaven`
- 路径：光辉；阶位：皇；瞄准：目标/Enemies；射程：28；冷却：60s
- 效果：一柄房屋高的光剑剑尖朝下砸落在目标上，矗立于地面。
- 结算：BreakRoof(radius=1.5)；Strike(damage=150, damageDef=Burn, armorPenetration=0.8, stun=2, onHit=)；Pattern(points=, radius=1.6, damage=60, damageDef=Burn, stun=1, buildings=true)

### 第 15 层

#### **第二黎明**（second dawn）`MO_Spell_Light_SecondDawn`
- 路径：恩典；阶位：神；瞄准：地点；射程：14；冷却：15000s
- 效果：夜幕落下，一轮太阳从地面升起，死去的人立于日轮之前起身：无论死去多久，无论死状如何，皆完好而痊愈。它还会归还一位暗系法师夺走的亲和。每季一次，施法后施法者需沉睡一天。
- 结算：Resurrect(radius=1.5, heal=true, sickness=false, lost=true, price=MO_Light_Spent, priceDuration=1000)；Heal(radius=4, amount=500, tend=true, bloodLoss=1, scars=true)；TakeAffinity(radius=4, giveBack=true)

#### **降临**（advent）`MO_Spell_Light_Advent`
- 路径：光辉；阶位：神；瞄准：地点；射程：34；冷却：600s
- 效果：有什么到来了。两翼在原野上空张开，光随之落下。
- 结算：Pattern(points=, radius=4.6, damage=85, damageDef=Burn, stun=3, onHit=)；Heal(radius=14, amount=50, tend=true, tendQuality=0.8)；Zone(radius=14, duration=3, interval=0.5, hediff=MO_Light_Untouchable, severity=1, alliesOnly=true)；Hediff(hediff=MO_Light_Drained, duration=330)

### 领域（Domain）

#### **法力领域：极乐净土**（Mana Domain: Elysium）`MO_Spell_Light_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：光明系法术的巅峰：法师的法力化作极乐净土，铺展周身、随其同行。在其中，他们每一记光明系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，敌人目眩眼花，法师一方则缓缓愈合。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 雷（Lightning）<a id="lightning"></a>

### 第 1 层

#### **电光弹**（spark bolt）`MO_Spell_Lightning_SparkBolt`
- 路径：雷霆；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：掷向单个目标的一道闪电飞镖。雷霆之途的第一道法术。
- 结算：Strike(damage=10, damageDef=MO_Static, armorPenetration=0.2, onHit=)

#### **闪现步**（flash step）`MO_Spell_Lightning_FlashStep`
- 路径：雷兽；阶位：学徒；瞄准：地点；射程：16；施法：0.3s；冷却：5s；位移落点
- 效果：法师化作一道闪电，从此处瞬间抵达彼处。
- 结算：Teleport(delay=0.05)

### 第 2 层

#### **电弧喷射**（arc spray）`MO_Spell_Lightning_ArcSpray`
- 路径：静电；阶位：学徒；瞄准：方向；射程：7；长度：7；引导≤2.5s；冷却：3s
- 效果：从施法者双手中抛射闪电，只要持续引导便会不断喷发。
- 结算：Cone(angle=40, interval=0.25, damage=2, damageDef=Burn, pawnsOnly=true, onHit=)

### 第 3 层

#### **充能**（charge）`MO_Spell_Lightning_Charge`
- 路径：电能；阶位：学徒；瞄准：地点；射程：14；引导≤8s；冷却：60s
- 效果：将闪电灌入一块电池。
- 结算：Barrage(bound=true, interval=0.5, radius=0, seek=0, effects=)

#### **闪电突袭**（flash strike）`MO_Spell_Lightning_FlashStrike`
- 路径：雷兽；阶位：熟练；瞄准：目标；射程：14；施法：0.4s；冷却：6s
- 效果：法师刹那间闪至某人身旁，挥出一击，又在雷声响起之前回到原地。
- 结算：FlashStrike(damage=22, armorPenetration=0.3, stun=0.5, away=0.2)

### 第 4 层

#### **电击复苏**（jolt）`MO_Spell_Lightning_Jolt`
- 路径：电能；阶位：学徒；瞄准：目标/Allies；射程：6；冷却：6s
- 效果：一道电击贯通盟友的胸腔：让停跳的心脏重新搏动，唤醒倒地之人。
- 结算：Heal(amount=0, cure=)；Hediff(hediff=MO_Lightning_Jolted, duration=30, byLevel=true)

#### **静电陷阱**（static snare）`MO_Spell_Lightning_StaticSnare`
- 路径：静电；阶位：熟练；瞄准：目标/Enemies；射程：18；冷却：12s
- 效果：电荷之柱立在目标四周，把他们钉在原处。
- 结算：Hediff(hediff=MO_Lightning_Snared, duration=5, byLevel=true)

#### **连锁闪电**（chain lightning）`MO_Spell_Lightning_ChainLightning`
- 路径：雷霆；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：6s
- 效果：从施法者双手射向目标的辫状闪电，随后从目标身上跃向下一个，再下一个。
- 结算：Chain(link=braid, damage=15, damageDef=MO_Static, armorPenetration=0.25, jumps=2, range=5, falloff=0.8, stun=0.5, onHit=)

### 第 6 层

#### **雷霆霹雳**（thunderbolt）`MO_Spell_Lightning_Thunderbolt`
- 路径：雷霆；阶位：精通；瞄准：地点；射程：24；冷却：10s；需露天
- 效果：自天空召唤霹雳降落到目标身上。
- 结算：Burst(radius=1.5, damage=40, damageDef=MO_Static, armorPenetration=0.4, stun=1, onHit=)

#### **雷暴披风**（thunder mantle）`MO_Spell_Lightning_ThunderMantle`
- 路径：雷兽；阶位：精通；瞄准：自身；冷却：75s
- 效果：施法者周身缠绕闪电：效果持续期间，奔跑、施法与恢复速度都会加快。
- 结算：Hediff(hediff=MO_Lightning_ThunderMantle, duration=45, severityByLevel=true)

### 第 7 层

#### **电弧焊接**（arc weld）`MO_Spell_Lightning_ArcWeld`
- 路径：电能；阶位：精通；瞄准：地点；射程：6；引导≤8s；冷却：20s
- 效果：一道焊接电弧，修复破损之物：墙壁、机械，乃至机械体。
- 结算：Barrage(bound=true, interval=0.5, radius=0, seek=0, effects=)

### 第 8 层

#### **球形闪电**（ball lightning）`MO_Spell_Lightning_BallLightning`
- 路径：静电；阶位：圣者；瞄准：地点；射程：22；冷却：20s
- 效果：一团团闪电球自行漂移穿过区域，并在停驻的地方炸裂。
- 结算：Zone(radius=3.5, duration=4, interval=1, damage=2, damageDef=Burn)；Barrage(count=3, duration=0.5, radius=3.5, seek=0.5, effects=)

#### **闪电长矛**（lightning spear）`MO_Spell_Lightning_LightningSpear`
- 路径：雷霆；阶位：圣者；瞄准：地点；射程：26；冷却：15s
- 效果：一杆锻造的闪电标枪，掷出后扎入地面并炸裂。
- 结算：Strike(damage=20, damageDef=MO_Static, armorPenetration=0.5)；Burst(radius=2.5, damage=55, damageDef=MO_Static, armorPenetration=0.5, stun=1.5, onHit=)

### 第 9 层

#### **避雷针**（lightning rod）`MO_Spell_Lightning_LightningRod`
- 路径：电能；阶位：圣者；瞄准：地点；射程：18；冷却：300s；需露天
- 效果：竖起一根雷电之杆，让每一场风暴都击中它而不是殖民地。
- 结算：Spawn(duration=1000)；Zone(radius=3, duration=1000, interval=1, extinguish=true)

#### **雷兽召唤**（raiju）`MO_Spell_Lightning_Raiju`
- 路径：雷兽；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一头雷兽。闪电之灵：链状闪电自它身上跃过召唤者的敌人。它追随召唤者，并肩作战60秒，随后化回雷电；被击倒时，它会立刻消散。
- 结算：Burst(radius=1.5, damage=15, damageDef=MO_Static, stun=0.5)；Summon(kind=MO_Summon_Raiju, count=1, duration=60, casts=MO_Spell_Lightning_ChainLightning, detect=14, interval=3)

### 第 10 层

#### **雷暴**（thunderstorm）`MO_Spell_Lightning_Thunderstorm`
- 路径：静电；阶位：王；瞄准：地点；射程：26；引导≤20s；冷却：60s；需露天
- 效果：一团雷雨云向十二格地面倾泻闪电，只要施法者持续引导便会不停降落。
- 结算：Barrage(bound=true, interval=0.35, radius=5, seek=0.5, effects=)

#### **惊雷**（thunderclap）`MO_Spell_Lightning_Thunderclap`
- 路径：雷霆；阶位：王；瞄准：地点；射程：26；冷却：45s；无视视野；需露天
- 效果：一道重磅落雷，加上化为可见形态的雷声：一圈闪电环在地面上疾速向外扩散。
- 结算：Burst(radius=3, damage=70, damageDef=MO_Static, armorPenetration=0.6, stun=2)；Burst(radius=6, damage=25, damageDef=MO_Static, armorPenetration=0.3, falloff=false, stun=1, onHit=)；Burst(radius=6, damage=15, damageDef=EMP, falloff=false)

### 第 11 层

#### **风暴飞升**（storm ascension）`MO_Spell_Lightning_StormAscension`
- 路径：雷兽；阶位：王；瞄准：地点；射程：30；施法：1s；冷却：40s；位移落点；无视视野；需露天
- 效果：法师化作一道闪电升上天空，再降落到目标身上。
- 结算：Hediff(hediff=MO_Lightning_Ascended, duration=1)；Teleport；Burst(radius=2.4, damage=45, damageDef=MO_Static, armorPenetration=0.5, stun=1.5, spareCaster=true, onHit=)

### 第 13 层

#### **雷龙**（thunder dragon）`MO_Spell_Lightning_ThunderDragon`
- 路径：雷霆；阶位：皇；瞄准：地点；射程：28；冷却：75s；无视视野；需露天
- 效果：一条闪电巨龙从天而降，直扑目标。
- 结算：Burst(radius=5.5, damage=120, damageDef=MO_Static, armorPenetration=0.7, stun=2.5, onHit=)；Burst(radius=8, damage=20, damageDef=EMP, falloff=false)；Zone(radius=5.5, duration=3, interval=0.5, damage=2, damageDef=Burn, hediff=MO_Lightning_Shocked, severity=0.5)

### 第 14 层

#### **天谴**（judgement）`MO_Spell_Lightning_Judgement`
- 路径：雷霆；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野；需露天
- 效果：苍穹一击：一道房屋宽的巨型闪电。
- 结算：Burst(radius=4, damage=250, damageDef=MO_Static, armorPenetration=1, stun=3)；Burst(radius=12, damage=80, damageDef=MO_Static, armorPenetration=0.6, stun=4, onHit=)；Burst(radius=15, damage=30, damageDef=EMP, falloff=false)；Zone(radius=9, duration=4, interval=0.5, damage=3, damageDef=Burn, hediff=MO_Lightning_Shocked, severity=0.5)

### 领域（Domain）

#### **法力领域：奥林匹斯**（Mana Domain: Olympus）`MO_Spell_Lightning_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：雷电系法术的巅峰：法师的法力化作奥林匹斯，铺展周身、随其同行。在其中，他们每一记雷电系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，法师一方奔跑更快，敌人不时被震晕。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## Mana<a id="mana"></a>

### 第 1 层

#### **法力护盾**（mana shield）`MO_Spell_Mana_ManaShield`
- 路径：护；阶位：学徒；瞄准：自身；冷却：60s
- 效果：一枚晶石将法师笼罩：在其维持期间，袭向法师的攻击以法力代偿，而不以血肉。
- 结算：Hediff(hediff=MO_Mana_Shielded, duration=60)

#### **法力弹**（mana bolt）`MO_Spell_Mana_ManaBolt`
- 路径：力；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一道朴素的力之弹射向单个目标：其中没有火，没有寒，唯有法力。每位法师都有的攻击。
- 结算：Strike(damage=11, damageDef=Blunt, armorPenetration=0.15)

### 第 2 层

#### **法力转移**（mana transfer）`MO_Spell_Mana_ManaTransfer`
- 路径：织；阶位：学徒；瞄准：目标/Allies；射程：14；冷却：10s
- 效果：将法师自身的法力转交另一位法师。
- 结算：ManaFlow(amount=40)

#### **法力感知**（mana sense）`MO_Spell_Mana_ManaSense`
- 路径：心；阶位：学徒；瞄准：自身；冷却：30s
- 效果：法师聆听四野。一段时间内，二十格之内所有生灵的方位尽在其感知之中，有无墙壁皆然。
- 结算：Sense(radius=20, duration=12)

#### **力之推**（force push）`MO_Spell_Mana_ForcePush`
- 路径：力；阶位：学徒；瞄准：方向；射程：5；长度：5；冷却：5s
- 效果：一块力之厚板以平面迎面掷出：被它撞上的人会被掀翻倒退。
- 结算：Sweep(angle=40, enemiesOnly=false, damage=5, damageDef=Blunt)；Knockback(angle=40, enemiesOnly=false, distance=5, wallStun=1.5)

#### **手臂强化**（arm reinforcement）`MO_Spell_Mana_ArmReinforcement`
- 路径：体；阶位：学徒；瞄准：自身；冷却：60s
- 效果：法力灌入双臂：一段时间内，法师打击更有力，负重更多。
- 结算：Hediff(hediff=MO_Mana_ArmReinforcement, duration=40, severityByLevel=true)

### 第 3 层

#### **法师之手**（mage hand）`MO_Spell_Mana_MageHand`
- 路径：心；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：三枚小晶石抓住远处之物，将其送到法师所指之处。
- 结算：MageHand

#### **腿部强化**（leg reinforcement）`MO_Spell_Mana_LegReinforcement`
- 路径：体；阶位：学徒；瞄准：自身；冷却：60s
- 效果：法力沉入双腿：一段时间内，法师跑得超越凡躯应有的极限。
- 结算：Hediff(hediff=MO_Mana_LegReinforcement, duration=40, severityByLevel=true)

### 第 4 层

#### **法术增强**（empower）`MO_Spell_Mana_Empower`
- 路径：织；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：60s
- 效果：人字形纹章立于盟友头顶：一段时间内，其法术比自身更加强大。
- 结算：Hediff(hediff=MO_Mana_Empowered, duration=45, severityByLevel=true)

#### **千里眼**（far sight）`MO_Spell_Mana_FarSight`
- 路径：心；阶位：熟练；瞄准：地点；射程：45；冷却：30s；无视视野
- 效果：一只眼睛在远方睁开，数秒之内法师可见彼处的一切。
- 结算：Reveal(radius=7)

#### **法力飞弹**（mana missiles）`MO_Spell_Mana_ManaMissiles`
- 路径：力；阶位：熟练；瞄准：目标/Enemies；射程：22；引导≤4s；冷却：6s
- 效果：引导飞弹，在法术持续引导期间：一枚接一枚离开法师，向外侧绕开，再朝被瞄准之人袭去，无论其逃到了哪里。
- 结算：Strike(damage=2.5, damageDef=Blunt, armorPenetration=0.3)

#### **法力跳跃**（mana jump）`MO_Spell_Mana_ManaJump`
- 路径：体；阶位：熟练；瞄准：地点；射程：16；施法：0.4s；冷却：12s；位移落点
- 效果：法师将法力凝聚于双腿跃起：越过路途上的一切障碍，落向一处目光所及之地。
- 结算：Leap

#### **闪烁**（blink）`MO_Spell_Mana_Blink`
- 路径：动；阶位：学徒；瞄准：地点；射程：12；施法：0.4s；冷却：8s；位移落点
- 效果：法师从原地消失，出现在数步之外一处其目光可见的位置。
- 结算：Teleport(delay=0.12)

### 第 5 层

#### **法力之刃**（mana blade）`MO_Spell_Mana_ManaBlade`
- 路径：织；阶位：熟练；瞄准：自身；冷却：120s
- 效果：一柄法力凝聚的长剑被召入法师手中。其原本持握之物被收起，直至法刃消散。
- 结算：SummonWeapon(weapon=MeleeWeapon_LongSword, stuff=MO_ManaStuff, hediff=MO_Mana_BladeHeld, duration=90)

#### **封印**（seal）`MO_Spell_Mana_Seal`
- 路径：心；阶位：熟练；瞄准：地点；射程：14；冷却：10s
- 效果：一道门闩横在门上，再以钉贯穿门闩。任何人都无法打开它；若设于已上锁的门上，它反而会将其打开。
- 结算：Seal(duration=60)

#### **全身强化**（body reinforcement）`MO_Spell_Mana_BodyReinforcement`
- 路径：体；阶位：熟练；瞄准：自身；冷却：75s
- 效果：法力贯通全身，将血肉淬硬：一段时间内，打击被偏转，漏过的伤害更轻，疼痛也被钝化。
- 结算：Hediff(hediff=MO_Mana_BodyReinforcement, duration=40, severityByLevel=true)

### 第 6 层

#### **悬浮**（levitate）`MO_Spell_Mana_Levitate`
- 路径：动；阶位：精通；瞄准：自身；冷却：60s
- 效果：法师离开地面：以行走的速度越过水面、泥沼、陷阱与矮墙。
- 结算：Hediff(hediff=MO_Mana_Levitating, duration=45, byLevel=true)

#### **回返**（recall）`MO_Spell_Mana_Recall`
- 路径：动；阶位：熟练；瞄准：自身；冷却：4s
- 效果：法师在所站之处留下锚点。此后无论身在地图何处，再次施放便可将其带回锚点。
- 结算：Recall(duration=600, leaveFx=MO_Mana_Blink, arriveFx=MO_Mana_Blink_Arrive)

### 第 7 层

#### **法力护甲**（mana armor）`MO_Spell_Mana_ManaArmor`
- 路径：护；阶位：精通；瞄准：目标/Allies；射程：14；冷却：45s
- 效果：五片力之甲板覆于盟友身上：胸、肩、双臂。
- 结算：Hediff(hediff=MO_Mana_Armored, duration=60, severityByLevel=true)

#### **法力汲取**（mana drain）`MO_Spell_Mana_ManaDrain`
- 路径：织；阶位：精通；瞄准：目标/Enemies；射程：16；冷却：15s
- 效果：一条法术纽带自法师连向另一位法师，对方的法力便循此回流。
- 结算：ManaFlow(drain=true, amount=30)

#### **束缚**（bind）`MO_Spell_Mana_Bind`
- 路径：心；阶位：精通；瞄准：目标/Enemies；射程：20；冷却：25s
- 效果：四枚晶石立于一人四周，其间连成的构架被拉紧。在其维持期间，此人无法动弹。
- 结算：Hediff(hediff=MO_Mana_Bound, duration=6, byLevel=true)

#### **力之长枪**（force lance）`MO_Spell_Mana_ForceLance`
- 路径：力；阶位：精通；瞄准：方向；射程：10；长度：10；冷却：8s
- 效果：一枚十格长的力之晶石自手中突刺而出：贯穿其直线上的所有事物。
- 结算：Sweep(width=1, enemiesOnly=false, damage=24, damageDef=Stab, armorPenetration=0.5)

### 第 8 层

#### **驱散**（dispel）`MO_Spell_Mana_Dispel`
- 路径：护；阶位：精通；瞄准：目标；射程：20；冷却：15s
- 效果：一枚六边形合拢于一人身上并穿过其身。附着其上的魔法随之消散。
- 结算：Dispel

#### **传送**（teleport）`MO_Spell_Mana_Teleport`
- 路径：动；阶位：圣者；瞄准：地点；射程：40；冷却：60s；位移落点；无视视野
- 效果：一枚巨大晶石将法师包裹其中，随后法师已身在别处：地图上任何其见过的地方，无论当时是否在视线内。
- 结算：Teleport(delay=0.9)

#### **互换**（swap）`MO_Spell_Mana_Swap`
- 路径：动；阶位：精通；瞄准：目标；射程：20；冷却：20s
- 效果：法师与一名其目光所及之人互换位置。
- 结算：Teleport(swap=true, delay=0.05)

### 第 9 层

#### **奥术仆役**（arcane servant）`MO_Spell_Mana_ArcaneServant`
- 路径：织；阶位：圣者；瞄准：地点；射程：16；冷却：180s
- 效果：一个劳作而不见身影的存在：一枚晶石，加上两枚当手的小晶石。它搬运、清扫，维持一段时间。
- 结算：Spawn(duration=120, radius=12)

#### **隐形**（invisibility）`MO_Spell_Mana_Invisibility`
- 路径：心；阶位：圣者；瞄准：目标/Allies；射程：14；冷却：90s
- 效果：晶石的轮廓在盟友周身浮现、碎裂、消散，人亦随之隐去：无人得见，直到其出手攻击。
- 结算：Hediff(hediff=MO_Mana_Unseen, duration=20, byLevel=true)

#### **投掷**（hurl）`MO_Spell_Mana_Hurl`
- 路径：力；阶位：圣者；瞄准：地点；射程：22；冷却：20s
- 效果：六枚晶石合拢抓住一人或一块岩石，将其举起，掷向法师所指之处。两者皆会受伤。
- 结算：Strike(damage=18, damageDef=Blunt, stun=1.5)；Knockback(distance=8, wallStun=2.5)

### 第 10 层

#### **法力穹顶**（mana dome）`MO_Spell_Mana_ManaDome`
- 路径：护；阶位：圣者；瞄准：地点；射程：22；冷却：180s
- 效果：法力化作一片穹顶笼罩一地：笼罩一支小队、一栋房屋；对足够强大的法师，可罩住整个殖民地。穹顶矗立期间，其中之事不受任何伤害。
- 结算：Dome(radius=7, duration=30)

### 第 11 层

#### **反制法术**（counterspell）`MO_Spell_Mana_Counterspell`
- 路径：护；阶位：王；瞄准：目标/Enemies；射程：26；冷却：45s
- 效果：两半晶石在一名正在施法的人身上合拢。其法术被打断，魔法被封锁一段时间。
- 结算：Counterspell(hediff=MO_Mana_Silenced, duration=12, byLevel=true)

#### **法力爆裂**（mana burst）`MO_Spell_Mana_ManaBurst`
- 路径：力；阶位：王；瞄准：地点；射程：26；冷却：40s
- 效果：太多的法力装不进一颗晶石：一枚巨大晶石在法师所指处立起，随即四散炸裂。注入的法力越多，爆裂越大。
- 结算：Burst(radius=3.2, damage=34, damageDef=Bomb)

### 第 12 层

#### **传送门**（gate）`MO_Spell_Mana_Gate`
- 路径：动；阶位：皇；瞄准：地点；射程：40；冷却：120s；位移落点；无视视野
- 效果：两道门扉，一在法师身旁，一在其所指之处：只要它们矗立，走入一扇之人便从另一扇走出。
- 结算：Gate(duration=30)；Owns

### 第 14 层

#### **法力无拘**（mana unbound）`MO_Spell_Mana_ManaUnbound`
- 路径：织；阶位：神；瞄准：自身；冷却：600s
- 效果：短短时间内，法师的法力深不见底：所有法术皆可免费施展，也无需等待恢复。结束时，法师力竭倒地。
- 结算：Hediff(hediff=MO_Mana_Unbound, duration=20)


## 金属（Metal）<a id="metal"></a>

### 第 1 层

#### **铁皮术**（iron skin）`MO_Spell_Metal_IronSkin`
- 路径：铁壁；阶位：学徒；瞄准：目标/Allies；射程：14；冷却：15s
- 效果：短时间内把一名盟友的皮肤变成钢铁。
- 结算：Hediff(hediff=MO_Metal_IronSkin, duration=60, severityByLevel=true)

#### **钢镖**（steel dart）`MO_Spell_Metal_SteelDart`
- 路径：利刃；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：2s
- 效果：一枚锻钢飞镖掷向单个目标。利刃之途的第一道法术。
- 结算：Strike(damage=11, damageDef=Stab, armorPenetration=0.5)

### 第 2 层

#### **熔炼**（smelt）`MO_Spell_Metal_Smelt`
- 路径：锻造；阶位：学徒；瞄准：地点；射程：12；冷却：5s
- 效果：把矿石或熔渣熔成一根钢条。
- 结算：Transmute(radius=2, from=, to=Steel, ratio=12)

#### **搭电启动**（jumpstart）`MO_Spell_Metal_Jumpstart` （需要 Biotech）
- 路径：机械师；阶位：学徒；瞄准：目标/Allies；射程：18；冷却：10s；仅限机械体
- 效果：把法师的法力作为动力灌入己方一台机械体：充满电量的三分之一，等级越高充入越多。
- 结算：MechPower(energy=30)

### 第 3 层

#### **黄铜甲虫召唤**（brass beetle）`MO_Spell_Metal_MendMetal`
- 路径：锻造；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：在指定地点召唤一只黄铜甲虫。一只会发射钢镖的发条小甲虫。它追随召唤者，并肩作战60秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_BrassBeetle, count=1, duration=60, casts=MO_Spell_Metal_SteelDart, detect=14, interval=4)

#### **现场焊接**（field weld）`MO_Spell_Metal_FieldWeld` （需要 Biotech）
- 路径：机械师；阶位：学徒；瞄准：目标/Allies；射程：14；冷却：12s；仅限机械体
- 效果：在机械体原地把它身上的损伤焊补好。
- 结算：Heal(amount=40, scars=true)

### 第 4 层

#### **神盾**（aegis）`MO_Spell_Metal_Aegis`
- 路径：铁壁；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：在一名盟友身前的空气中锻造出一面圆盾：它会转动迎向任何来袭之物。
- 结算：Hediff(hediff=MO_Metal_Aegis, duration=25)

#### **铁猎犬召唤**（iron hound）`MO_Spell_Metal_Chakram`
- 路径：利刃；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：在指定地点召唤一只铁猎犬。一只由铆接铁皮拼成的猎犬。它追随召唤者，并肩作战75秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_IronHound, count=1, duration=75)

#### **磁石牵引**（magnet pull）`MO_Spell_Metal_MagnetPull`
- 路径：磁力；阶位：熟练；瞄准：目标/Enemies；射程：16；冷却：8s
- 效果：将目标，或者他们身上穿着的金属，拉向施法者。
- 结算：Strike(damage=6, damageDef=Blunt, armorPenetration=0.3, stagger=1.5)；Knockback(toward=Caster, distance=12, wallStun=1)

### 第 5 层

#### **加固**（reinforce）`MO_Spell_Metal_Reinforce`
- 路径：锻造；阶位：熟练；瞄准：地点；射程：14；冷却：10s
- 效果：在一面墙或门上铆接一块钢板：想要破坏它就要付出多得多的力气。
- 结算：Fortify(radius=2.5, points=250, duration=900)

#### **雷霆一锤**（hammer blow）`MO_Spell_Metal_HammerBlow`
- 路径：锻造；阶位：熟练；瞄准：目标；射程：1.5；施法：0.4s；冷却：9s；近身施放
- 效果：一把战锤在法师挥动的当口于其手中锻得白热，落到地面时已经冷却成钢铁。被它击中的人会踉跄失稳，其身上的任何防护都会被打碎一段时间：对它的每一击都会造成更大伤害。
- 结算：Strike(damage=24, damageDef=Blunt, armorPenetration=0.6, stagger=2)；Hediff(hediff=MO_Metal_Sundered, duration=15, severityByLevel=true)

#### **超频**（overclock）`MO_Spell_Metal_Overclock` （需要 Biotech）
- 路径：机械师；阶位：熟练；瞄准：目标/Allies；射程：16；冷却：30s；仅限机械体
- 效果：在一分钟内驱使一台机械体突破自身极限：移动、射击和打击更快，但耗电速度变为两倍。
- 结算：Hediff(hediff=MO_Mech_Overclocked, duration=60)

#### **磁脉冲**（magnetic pulse）`MO_Spell_Metal_MagneticPulse` （需要 Biotech）
- 路径：机械师；阶位：熟练；瞄准：地点；射程：22；冷却：20s
- 效果：在一处地点释放磁力脉冲：区域内每一台敌方机械体都会受到冲击并眩晕几秒钟。其余一切不受影响。
- 结算：MechPulse(radius=5, damage=6, stun=4)

### 第 6 层

#### **缴械**（disarm）`MO_Spell_Metal_Disarm`
- 路径：磁力；阶位：精通；瞄准：目标/Enemies；射程：20；冷却：14s
- 效果：从目标手中硬生生抽走武器。
- 结算：Disarm(pull=true)；Strike(damage=4, damageDef=Blunt, armorPenetration=0.2)；Hediff(hediff=MO_Metal_Wrenched, duration=8)

### 第 7 层

#### **铁砧蟹召唤**（anvil crab）`MO_Spell_Metal_ImpalingSpikes`
- 路径：利刃；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：在指定地点召唤一只铁砧蟹。一只背壳是铁砧、螯钳是锤子的螃蟹。它追随召唤者，并肩作战90秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_AnvilCrab, count=1, duration=90)

### 第 8 层

#### **唤刃**（conjure blade）`MO_Spell_Metal_ConjureBlade`
- 路径：锻造；阶位：精通；瞄准：自身；冷却：60s
- 效果：在施法者手中，或盟友手中，锻造出一柄利刃。它能持续一整天。
- 结算：SummonWeapon(weapon=MeleeWeapon_LongSword, stuff=Steel, hediff=MO_Metal_BladeHeld, duration=1000)

#### **锯盘**（sawblade）`MO_Spell_Metal_Sawblade`
- 路径：利刃；阶位：圣者；瞄准：方向；射程：24；长度：24；冷却：20s
- 效果：一个两格宽的锯齿圆盘，贴着地面投掷而出：它会碾碎其路线上的一切。
- 结算：Sweep(width=2, damage=18, damageDef=Cut, armorPenetration=0.45, stagger=1, hits=3, enemiesOnly=false)

#### **水银精召唤**（mercury）`MO_Spell_Metal_Mercury`
- 路径：磁力；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位水银精。水银之魂：向召唤者的敌人射出钢镖。它追随召唤者，并肩作战60秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Mercury, count=1, duration=60, casts=MO_Spell_Metal_SteelDart, detect=14, interval=3)

#### **铁壳**（iron shell）`MO_Spell_Metal_IronShell` （需要 Biotech）
- 路径：机械师；阶位：精通；瞄准：目标/Allies；射程：16；冷却：25s；仅限机械体
- 效果：用磁化钢板包裹一台机械体，替它承受原本针对它的攻击，直到外壳碎裂为止。
- 结算：Hediff(hediff=MO_Mech_Shelled, duration=30)

### 第 9 层

#### **废料收割**（scrap harvest）`MO_Spell_Metal_ScrapHarvest`
- 路径：锻造；阶位：圣者；瞄准：地点；射程：18；冷却：20s
- 效果：把一处区域内所有金属废料拖进同一堆。
- 结算：Gather(things=, radius=8)

### 第 10 层

#### **刃雨**（blade rain）`MO_Spell_Metal_BladeRain`
- 路径：利刃；阶位：王；瞄准：地点；射程：26；冷却：45s
- 效果：十几把长剑在目标上空锻造成型，然后坠落到它身上。
- 结算：Barrage(radius=3.5, count=12, duration=0.8, seek=0.6, effects=)

#### **锻炉牛召唤**（forge bull）`MO_Spell_Metal_IronStorm`
- 路径：磁力；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：在指定地点召唤一头锻炉牛。一头青甲板铸成的公牛，胸腔里藏着熔炉。它追随召唤者，并肩作战90秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_ForgeBull, count=1, duration=90)

### 第 11 层

#### **重型战甲**（juggernaut）`MO_Spell_Metal_Juggernaut`
- 路径：铁壁；阶位：王；瞄准：自身；冷却：90s
- 效果：一套板甲一片一片地合拢到施法者身上。
- 结算：Hediff(hediff=MO_Metal_Juggernaut, duration=45, severityByLevel=true)

#### **机械接管**（override）`MO_Spell_Metal_Override` （需要 Biotech）
- 路径：机械师；阶位：圣者；瞄准：目标/Enemies；射程：20；冷却：60s；仅限机械体
- 效果：用磁力夺取一台敌方机械体：它为法师作战一分钟，然后永久关机。拥有空闲带宽的机奴师法师可以收下它。已绑定机奴师的机械体无法被夺取。
- 结算：TakeMech(hediff=MO_Mech_Overridden, seconds=60)

### 第 12 层

#### **钢蝎召唤**（steel scorpion）`MO_Spell_Metal_IronLotus`
- 路径：利刃；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：在指定地点召唤一只钢蝎。一只装甲钢板铸成的巨蝎，长着铁剪与尾刃。它追随召唤者，并肩作战100秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_SteelScorpion, count=1, duration=100)

### 第 13 层

#### **黄铜巨像召唤**（brass colossus）`MO_Spell_Metal_BrassColossus`
- 路径：磁力；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：在指定地点召唤一座黄铜巨像。一座由黄铜与钢铸成的巨大发条守护者。它追随召唤者，并肩作战120秒，随后化回金属；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_BrassColossus, count=1, duration=120, casts=MO_Spell_Earth_Boulder, detect=14, interval=5)

### 第 14 层

#### **天罚之剑**（sword of heaven）`MO_Spell_Metal_SwordOfHeaven`
- 路径：利刃；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一柄宽广得连天空都容纳不下的巨剑，剑尖朝下楔入大地。
- 结算：BreakRoof(radius=3)；Burst(radius=11, damage=240, damageDef=Cut, armorPenetration=1, stun=3)；Knockback(toward=Out, radius=11, distance=4, wallStun=1, enemiesOnly=false)

#### **废料之生**（scrapborn）`MO_Spell_Metal_Scrapborn` （需要 Biotech）
- 路径：机械师；阶位：王；瞄准：地点；射程：16；冷却：120s
- 效果：在法师瞄准之处用钢铁和法力造出一台真正的机械体：随法术等级提升依次是小型机兵、纵火者、军团兵、蜂卫和百夫长。它作战一分半钟，随后散架成熔渣。拥有空闲带宽的机奴师法师可以收下它。
- 结算：Scrapborn(hediff=MO_Mech_Scrapborn, seconds=90, kinds=)

### 第 16 层

#### **重塑**（reforge）`MO_Spell_Metal_Reforge` （需要 Biotech）
- 路径：机械师；阶位：皇；瞄准：目标；射程：14；冷却：180s；仅限机械体
- 效果：把一台机械体的残骸重新熔铸起来：它完好地站起，为法师作战两分钟，然后再次关机。拥有空闲带宽的机奴师法师可以收下它。
- 结算：Reforge(hediff=MO_Mech_Reforged, seconds=120)

### 第 18 层

#### **机械之神**（machine god）`MO_Spell_Metal_MachineGod` （需要 Biotech）
- 路径：机械师；阶位：神；瞄准：自身；冷却：1200s
- 效果：直到黎明，地图上每一台没有机奴师管辖的机械体都会为法师效力，敌方机械体也不例外；黎明时被它夺取的机械体会关机。法师自己的机械体则被超频直到黎明。
- 结算：MachineGod(hediff=MO_Mech_Taken, own=MO_Mech_Overclocked, touch=MO_Metal_MachineTouch)

### 领域（Domain）

#### **法力领域：伏尔甘熔炉**（Mana Domain: Vulcan's Forge）`MO_Spell_Metal_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：金属魔法的巅峰：法师的法力以「伏尔甘熔炉」的形态在他周身铺开，并随他移动。领域之内，他的每一道金属法术都能无视视线命中领域内任意一处，施法与恢复速度增至三倍，威力提升四分之一；潜伏的敌人无所遁形，敌人的打击与射击会偏离目标，而法师一方获得护甲庇护。从法核最后阶段开启。持续半分钟，随等级提升延长并扩大范围；结束时法师的法力将全部耗尽。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 星（Star）<a id="star"></a>

### 第 1 层

#### **猎户腰带**（orion's belt）`MO_Spell_Star_OrionsBelt`
- 路径：星座；阶位：学徒；瞄准：地点；射程：20；冷却：6s
- 效果：三颗星沿瞄准线排成一行，首尾相接共九格，由一条线相连，剑挂在线上，化作三颗暗淡的星。每颗星都在原地炸裂，那条线会切割站在它上面的人：一个广阔的区域，只在其星星之下和沿其线的位置受到打击。星座之途的第一道法术。
- 结算：Pattern(points=, lines=, radius=1, damage=11, damageDef=Burn, lineWidth=1.2, lineDamage=7)；Pattern(points=, radius=0.7, damage=4, damageDef=Burn)；Pattern(points=, radius=1.5, damage=6, damageDef=Burn)

#### **星尘**（stardust）`MO_Spell_Star_Stardust`
- 路径：星辉；阶位：学徒；瞄准：地点；射程：20；冷却：2s
- 效果：向目标抛洒一把星尘。星尘在落点散开，细小的星辰在四周纷纷炸裂。星辉之途的第一道法术。
- 结算：Pattern(points=, radius=0.9, damage=3, damageDef=Burn)

### 第 2 层

#### **星标记**（starmark）`MO_Spell_Star_Starmark`
- 路径：星印；阶位：学徒；瞄准：地点；射程：20；冷却：1.5s
- 效果：在瞄准之处放一颗星于地面。它黯淡地等在那里，直到法师连星成线。标记星之途的第一道法术。
- 结算：Mark(limit=7, duration=1000)

### 第 3 层

#### **指路星**（guiding star）`MO_Spell_Star_GuidingStar`
- 路径：天穹；阶位：学徒；瞄准：地点；射程：16；冷却：5s
- 效果：一颗星在夜空中高悬于该处上空。在它之下出发的商队整夜赶路且不会迷路。
- 结算：Spawn(duration=330, limit=2)

#### **星辰掌**（star palm）`MO_Spell_Star_StarPalm`
- 路径：星座；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：6s；近身施放
- 效果：法师逼近对手，将一只手掌按在其身上：一颗星印穿其身，四个星点在其四周炸裂。
- 结算：Strike(damage=16, armorPenetration=0.25)；Burst(radius=1.9, damage=10, damageDef=Bomb, spareCaster=true)

#### **星云**（nebula）`MO_Spell_Star_Nebula`
- 路径：星辉；阶位：熟练；瞄准：地点；射程：22；引导≤6s；冷却：14s
- 效果：一片发光的气体云在区域上空铺开；星辰在其中点亮并就地炸裂，只要持续引导便会不停出现。
- 结算：Barrage(bound=true, radius=3, interval=0.4, seek=0.6, effects=)

### 第 4 层

#### **天鹅座**（cygnus）`MO_Spell_Star_Cygnus`
- 路径：星座；阶位：熟练；瞄准：地点；射程：22；冷却：10s
- 效果：天鹅：一个十二格宽的星之十字架落在目标上方，两翼向上弯起。十字的两条线都会切割，每颗星都会炸裂，天鹅之心最为猛烈。
- 结算：Pattern(points=, lines=, radius=1.05, damage=14, damageDef=Burn, lineWidth=1.3, lineDamage=7)；Pattern(points=, radius=1.8, damage=10, damageDef=Burn)

#### **星烙**（star brand）`MO_Spell_Star_StarBrand`
- 路径：星印；阶位：熟练；瞄准：目标；射程：20；冷却：3s
- 效果：在某人身上设一颗星。无论走到哪里，星都留在他上方，直到法师连星成线。
- 结算：Mark(limit=7, duration=1000)

### 第 5 层

#### **读星**（read the stars）`MO_Spell_Star_ReadTheStars`
- 路径：天穹；阶位：熟练；瞄准：自身；冷却：30s
- 效果：法师解读天空：星辰显示殖民地即将迎来什么，以及何时到来。
- 结算：Sense(radius=55, duration=25)

#### **原恒星**（protostar）`MO_Spell_Star_Protostar`
- 路径：星辉；阶位：精通；瞄准：地点；射程：24；冷却：14s
- 效果：光向目标上方一点汇聚并被点燃：一颗年轻恒星，闪烁着向大地洒下它的第一缕光。
- 结算：Pattern(points=, radius=3, damage=42, damageDef=Burn, stun=0.5)；Zone(radius=8, duration=1, interval=0.5, hediff=MO_Star_Dazzled, severity=1, enemiesOnly=true)

### 第 6 层

#### **天蝎座**（scorpius）`MO_Spell_Star_Scorpius`
- 路径：星座；阶位：精通；瞄准：地点；射程：22；冷却：14s
- 效果：一条十三格长的星之弯钩蜿蜒围绕目标，尾针出击：尾针之星打击最重且使人眩晕；弯钩的其余部分则切割。
- 结算：Pattern(points=, lines=, radius=1.05, damage=18, damageDef=Burn, lineWidth=1.3, lineDamage=9)；Pattern(points=, radius=2.0, damage=30, damageDef=Burn, stun=1.5)

#### **星行**（starwalk）`MO_Spell_Star_Starwalk`
- 路径：星印；阶位：精通；瞄准：地点；射程：18；施法：0.1s；冷却：8s；无视视野
- 效果：法师踏入虚空，沿一条星光之线从自己设下的一颗星里走出。
- 结算：Teleport(delay=0.1, toMark=true)

### 第 7 层

#### **红巨星**（red giant）`MO_Spell_Star_RedGiant`
- 路径：星辉；阶位：圣者；瞄准：地点；射程：26；冷却：30s
- 效果：一颗红巨大的恒星在区域上空膨胀，烧灼其下的一切；随后它坍缩成一颗白矮星，亮得无法直视，直视的人会失明。
- 结算：Zone(radius=3.3, duration=2.2, interval=0.5, damage=8, damageDef=Burn)；Pattern(points=, radius=3.6, damage=26, damageDef=Burn)；Zone(radius=9, duration=1, interval=0.5, hediff=MO_Star_Blinded, severity=1, enemiesOnly=true)

### 第 8 层

#### **昴星团**（pleiades）`MO_Spell_Star_Pleiades`
- 路径：星座；阶位：圣者；瞄准：地点；射程：24；冷却：24s
- 效果：七姐妹：七颗星在目标周围十格宽的蓝色薄雾中排成星结，依次炸裂：这是全途星数最少的星座，也是炸裂最猛的星座。
- 结算：Pattern(points=, lines=, radius=1.4, damage=42, damageDef=Burn, lineWidth=1.3, lineDamage=6)；Pattern(points=, radius=1.9, damage=16, damageDef=Burn)

### 第 9 层

#### **连星成线**（connect the stars）`MO_Spell_Star_ConnectTheStars`
- 路径：星印；阶位：圣者；瞄准：自身；射程：24；冷却：20s
- 效果：法师设下的每一颗星，无论在地面还是在人身上，都按设置的顺序依次相连：连线会切割，每颗星都会炸裂。
- 结算：Connect(damage=28, width=1.5, radius=1.8, burstDamage=45, damageDef=Burn)

#### **脉冲星**（pulsar）`MO_Spell_Star_Pulsar`
- 路径：星辉；阶位：王；瞄准：地点；射程：28；引导≤8s；冷却：45s
- 效果：一颗死去的恒星在目标上空旋转，只要施法者持续引导，它的两道射束就象灯塔的光束一样扫过四周：射束扫过之处皆被灼烧。
- 结算：Zone(radius=9, bound=true, interval=0.6, damage=8, damageDef=Burn)

### 第 10 层

#### **阿斯特瑞亚**（asteria）`MO_Spell_Star_Asteria`
- 路径：天穹；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位阿斯特瑞亚。夜空之魂：猎户三星打击其召唤者的敌人。它追随召唤者，并肩作战60秒，随后化回星光；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Asteria, count=1, duration=60, casts=MO_Spell_Star_OrionsBelt, detect=14, interval=4)

#### **猎人**（the hunter）`MO_Spell_Star_TheHunter`
- 路径：星座；阶位：王；瞄准：地点；射程：28；冷却：40s
- 效果：完整的猎户座，身高二十二格，立于目标上方，抬起长弓，沿瞄准线放出一只箭：箭贯穿整个原野，他身上的每颗星都会炸裂，每条线都会切割。
- 结算：Pattern(points=, lines=, radius=1.2, damage=30, damageDef=Burn, lineWidth=1.5, lineDamage=14)；Pattern(points=, radius=2.2, damage=30, damageDef=Burn)；Pattern(points=, lines=, radius=0.5, damage=0, damageDef=Burn, lineWidth=1.2, lineDamage=55)

### 第 11 层

#### **双星**（binary star）`MO_Spell_Star_BinaryStar`
- 路径：星辉；阶位：皇；瞄准：地点；射程：30；冷却：90s
- 效果：两颗恒星在目标上空互相环绕，越靠越近，越转越快，最终并合：夹在中间的东西被撕碎，并合后的星体随之炸裂。
- 结算：Pattern(points=, radius=5, damage=130, damageDef=Burn, stun=1.5)；Knockback(toward=Out, radius=7, distance=3, wallStun=1)

### 第 12 层

#### **星夜**（starry night）`MO_Spell_Star_StarryNight`
- 路径：天穹；阶位：王；瞄准：自身；冷却：300s
- 效果：地图上空白昼化为夜晚，繁星满天，持续半天。在这片星空下，每道星光法术都发挥完整的夜间威力，敌人视野变得模糊。
- 结算：Condition(condition=Eclipse, hours=12)；Weather(weather=Clear, duration=500)；Hediff(hediff=MO_Star_Starlit, duration=500)

#### **天龙座**（draco）`MO_Spell_Star_Draco`
- 路径：星座；阶位：皇；瞄准：地点；射程：30；冷却：70s
- 效果：一条三十三格长的星龙沿瞄准线蜿蜒横穿原野，龙头出击：其身躯之下的东西都被切割，其星星之下的东西都被灼烧，从头到尾。
- 结算：Pattern(points=, lines=, radius=1.2, damage=34, damageDef=Burn, lineWidth=1.6, lineDamage=18)；Pattern(points=, radius=2.4, damage=60, damageDef=Burn, stun=1.5)

### 第 13 层

#### **最后的星座**（the last constellation）`MO_Spell_Star_TheLastConstellation`
- 路径：星印；阶位：神；瞄准：自身；射程：20；冷却：600s
- 效果：夜幕落下。地图上每个敌人头顶设一颗星，无论其在何处，然后一个星座贯穿所有这些星：没有射程限制，无需视线。然后它燃烧。
- 结算：Condition(condition=Eclipse, hours=1)；StopAll(duration=5.2)；Barrage(radius=54, count=36, duration=1.8, seek=1, effects=)；Connect(damage=45, width=1.6, radius=2.2, burstDamage=110, damageDef=Burn)

#### **超新星**（supernova）`MO_Spell_Star_Supernova`
- 路径：星辉；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一颗恒星在原野上空诞生、膨胀、震颤然后死去。它的死亡扫过原野；它曾在之处留下一个星云，其中小星星还会持续形成并炸裂一阵。
- 结算：Pattern(points=, radius=11, damage=230, damageDef=Burn, stun=2)；Pattern(points=, radius=18, damage=70, damageDef=Burn)；Knockback(toward=Out, radius=18, distance=5, wallStun=1.5)；Barrage(radius=8, count=12, duration=4.5, seek=0.5, effects=)

### 领域（Domain）

#### **法力领域：星界海**（Mana Domain: Astral Sea）`MO_Spell_Star_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：星光系法术的巅峰：法师的法力化作星界海，铺展周身、随其同行。在其中，他们每一记星光系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，法师每施放一记法术，便有一颗星打击一名敌人。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 时（Time）<a id="time"></a>

### 第 1 层

#### **撤销**（undo）`MO_Spell_Time_Undo`
- 路径：回溯；阶位：学徒；瞄准：目标/Allies；射程：16；冷却：4s
- 效果：盟友最近几秒所受的伤口闭合：流失的鲜血倒流回体内，最后一道伤口由光缝合。回溯之途的第一道法术。
- 结算：Heal(amount=12, maxAge=12, tend=true, tendQuality=0.5, bloodLoss=0.15)

#### **缓滞**（slow）`MO_Spell_Time_Slow`
- 路径：节律；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：5s
- 效果：目标的时间变得迟缓：一根光的发条绕其双脚一圈圈松开，咔嗒一声比一声迟，其所做的一切也随之迟来。节拍之途的第一道法术。
- 结算：Hediff(hediff=MO_Time_Slowed, duration=8, byLevel=true)

### 第 2 层

#### **凋年**（wither）`MO_Spell_Time_Wither`
- 路径：迟暮；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：5s
- 效果：目标稍稍变老：其头顶的一只小表飞速前进，钟点逐一碎成尘埃，其衣物装备也随之磨损生锈。岁月之途的第一道法术。
- 结算：Age(years=3)；Hediff(hediff=MO_Time_Withered, duration=12, byLevel=true)；Wear(fraction=0.15)

#### **秒针掷击**（second hand）`MO_Spell_Time_SecondHand`
- 路径：回响；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：3s
- 效果：一根光之钟指针掷向单个目标。它命中之后，一秒钟后，它的残影会在其所站之处再度命中。回声之途的第一道法术。
- 结算：Strike(damage=7, damageDef=Cut, armorPenetration=0.2)；Pattern(points=, radius=1.2, damage=7, damageDef=Cut)

#### **敏思**（quickened mind）`MO_Spell_Time_QuickenedMind`
- 路径：借时；阶位：学徒；瞄准：自身；冷却：60s
- 效果：法师的头脑在一段时间内运转更快：学习、研究和工作都更快。代价是施法者数日的寿命。借取之途的第一道法术。
- 结算：Hediff(hediff=MO_Time_QuickenedMind, duration=60, byLevel=true)；Age(casterYears=0.05)

### 第 3 层

#### **回溯步**（rewind step）`MO_Spell_Time_RewindStep`
- 路径：回溯；阶位：熟练；瞄准：目标；射程：18；冷却：10s
- 效果：任何人，无论友敌，都会被送回三秒钟前所站的位置。
- 结算：Rewind(seconds=3)

#### **静止的一秒**（stopped second）`MO_Spell_Time_StoppedSecond`
- 路径：节律；阶位：熟练；瞄准：目标；射程：1.5；施法：0.3s；冷却：8s；近身施放
- 效果：法师贴近某人，在其周身定住一秒钟。这一秒内法师挥砍六次；时间重新流动时，所有斩击一齐落下。
- 结算：Strike(damage=5, damageDef=Cut, armorPenetration=0.3)；Strike(damage=5, damageDef=Cut, armorPenetration=0.3)；Strike(damage=5, damageDef=Cut, armorPenetration=0.3)；Strike(damage=5, damageDef=Cut, armorPenetration=0.3)；Strike(damage=5, damageDef=Cut, armorPenetration=0.3)；Strike(damage=5, damageDef=Cut, armorPenetration=0.3)

#### **加速**（quicken）`MO_Spell_Time_Quicken`
- 路径：节律；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：10s
- 效果：一名盟友的时间在一段时间内加快运转：一只秒表在其头顶飞转并将速度灌入其身，效果消退之前，其移动和工作都更快。
- 结算：Hediff(hediff=MO_Time_Quickened, duration=30, byLevel=true, severityByLevel=true)

### 第 4 层

#### **催熟**（ripen）`MO_Spell_Time_Ripen`
- 路径：迟暮；阶位：熟练；瞄准：地点；射程：16；冷却：15s
- 效果：该处周围的植物在一瞬间度过数日：破土、生长与成熟同时完成，即时可以收割。
- 结算：Grow(radius=5, harvestable=true)

#### **窃时**（time steal）`MO_Spell_Time_TimeSteal`
- 路径：借时；阶位：熟练；瞄准：目标/Enemies；射程：16；冷却：20s
- 效果：一支由钟指针构成的光之鱼叉刺入敌人，数年岁月沿一条时间之带被抽出，没入法师的怀表；其人衰老。表中所存的岁月将代为支付法师下一道借取之途法术的代价，而不取法师自身的寿数。
- 结算：Age(years=6, casterYears=-2, minAge=18)；Hediff(hediff=MO_Time_Withered, duration=10)

#### **时间炸弹**（time bomb）`MO_Spell_Time_TimeBomb`
- 路径：回响；阶位：熟练；瞄准：目标/Enemies；射程：20；冷却：12s
- 效果：一枚光之怀表钳在敌人身上，倒数三秒。期间他所受的伤害被暂时扣留，归零之时一并落下，且更为沉重。
- 结算：Hediff(hediff=MO_Time_TimeBomb, duration=3)；Strike(damage=12, damageDef=Cut, armorPenetration=0.2)

### 第 5 层

#### **一刻**（moment）`MO_Spell_Time_Moment`
- 路径：回溯；阶位：精通；瞄准：目标/Allies；射程：16；冷却：20s
- 效果：在一名盟友身上设一个「一刻」：将其所站位置、伤势与法力保存为一个可以回溯而至的时间点。携带期间，一枚小小的光之怀表悬于其头顶。
- 结算：Owns；Moment(hediff=MO_Time_Moment, duration=600)

#### **催老**（age）`MO_Spell_Time_Age`
- 路径：迟暮；阶位：精通；瞄准：目标/Enemies；射程：22；冷却：25s
- 效果：目标在几秒钟内老去数年，被卷入一个越转越快的时光漩涡，直到一声沉重的嘀嗒将其停住。脱身时，他们更虚弱、更迟缓。
- 结算：Age(years=20)；Hediff(hediff=MO_Time_Aged, duration=40, byLevel=true)

#### **借技**（borrowed skill）`MO_Spell_Time_BorrowedSkill`
- 路径：借时；阶位：精通；瞄准：自身；冷却：90s
- 效果：法师向未来的自己借来一门技能：未来的自我步入其身，其一项技能在一段时间内大幅提高。代价约为施法者一年寿命。
- 结算：Hediff(hediff=MO_Time_BorrowedSkill, duration=60, byLevel=true)；Age(casterYears=1)

#### **回声**（echo）`MO_Spell_Time_Echo`
- 路径：回响；阶位：精通；瞄准：自身；冷却：25s
- 效果：一个法师的分身走至其身旁并驻留。法师施放的下一个法术会发生两次：一次出自本人，一次出自分身。
- 结算：Hediff(hediff=MO_Time_Echo, duration=30)

#### **定格**（freeze frame）`MO_Spell_Time_FreezeFrame`
- 路径：节律；阶位：精通；瞄准：目标/Enemies；射程：22；冷却：25s
- 效果：一名敌人被封入时间静止的球体之中：无法移动或行动，任何事物也触碰不到他，直到球体破碎，其时间才从停驻之处继续流转。
- 结算：Hediff(hediff=MO_Time_FrozenInTime, duration=5, byLevel=true)

### 第 7 层

#### **二次机会**（second chance）`MO_Spell_Time_SecondChance`
- 路径：回溯；阶位：圣者；瞄准：目标/Allies；射程：14；冷却：60s
- 效果：施加在盟友身上的一道守护：一次，本会将其打倒或杀死的一击会被撤销，守护随之破碎。
- 结算：Hediff(hediff=MO_Time_SecondChance, duration=120, byLevel=true)

#### **快进**（fast forward）`MO_Spell_Time_FastForward`
- 路径：迟暮；阶位：圣者；瞄准：地点；射程：22；引导≤15s；冷却：40s
- 效果：只要法术持续，该区域每秒钟便度过一天：日月在头顶飞驰，影子团团转动，那里生长或腐朽的一切每秒钟都经历一天的进程。
- 结算：Barrage(bound=true, radius=0.5, interval=1, seek=0, effects=)

#### **超频自我**（overclock）`MO_Spell_Time_Overclock`
- 路径：借时；阶位：圣者；瞄准：自身；冷却：120s
- 效果：法师所做的一切在一段时间内运转更快：移动、工作、战斗和施法都更快。代价约为施法者两年寿命。
- 结算：Hediff(hediff=MO_Time_Overclock, duration=45, byLevel=true, severityByLevel=true)；Age(casterYears=2)

#### **时空断裂**（chrono break）`MO_Spell_Time_ChronoBreak`
- 路径：回响；阶位：圣者；瞄准：地点；射程：24；冷却：30s
- 效果：一片时间之膜覆于某区域，随即开裂并碎裂：那里的接下来几秒钟在同一瞬间发生，站在其中的人会被这一整段时间同时击中。
- 结算：Pattern(points=, radius=3.5, damage=9, damageDef=Cut, onHit=)

#### **凯罗斯召唤**（kairos）`MO_Spell_Time_Kairos`
- 路径：节律；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位凯罗斯。时间之精魂：在召唤者的敌人脚下布下时空断点。它追随召唤者，并肩作战60秒，随后化回时间；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Kairos, count=1, duration=60, casts=MO_Spell_Time_ChronoBreak, detect=14, interval=8)

### 第 9 层

#### **归返一刻**（return）`MO_Spell_Time_Return`
- 路径：回溯；阶位：王；瞄准：自身；冷却：45s
- 效果：每一位携带「一刻」的盟友立即回到那一刻：回到当时所站的位置，带着当时的伤势与法力。
- 结算：Return

#### **返老还童**（rejuvenate）`MO_Spell_Time_Rejuvenate`
- 路径：迟暮；阶位：王；瞄准：目标/Allies；射程：16；冷却：60s
- 效果：一名盟友卸下岁月：其苍老佝偻之身被抽出体外，撕离而化为尘埃，年老的病痛亦随之而去。
- 结算：Age(years=-10, minAge=18, cureAge=true)

#### **未来之身**（future self）`MO_Spell_Time_FutureSelf`
- 路径：借时；阶位：王；瞄准：自身；冷却：240s
- 效果：一段时间内，法师成为数年后的自己，拥有那个自我的技能与法核。结束时他们会变老：代价约为施法者五年寿命。
- 结算：Hediff(hediff=MO_Time_FutureSelf, duration=90, byLevel=true, severityByLevel=true)；Age(casterYears=5)

#### **残影**（after-image）`MO_Spell_Time_Afterimage`
- 路径：回响；阶位：王；瞄准：自身；冷却：90s
- 效果：法师的过去之身留驻其所立之处，化作表盘上的一个光影人形，在持续期间重复法师施放的每一道法术。
- 结算：Hediff(hediff=MO_Time_Afterimage, duration=20)

#### **渐快领域**（accelerando）`MO_Spell_Time_Accelerando`
- 路径：节律；阶位：王；瞄准：地点；射程：22；引导≤20s；冷却：60s
- 效果：一座巨大的光之时钟在区域上空铺开，越走越快：维持期间，其中的盟友移动和工作都更快。
- 结算：Zone(radius=4.5, bound=true, interval=0.5, hediff=MO_Time_Hasted, severity=1, alliesOnly=true, includeCaster=true)

### 第 10 层

#### **静滞力场**（stasis field）`MO_Spell_Time_StasisField`
- 路径：节律；阶位：皇；瞄准：地点；射程：26；引导≤12s；冷却：120s
- 效果：一座浑天仪式的光之穹顶在区域上方合拢，其中所有人乃至万物的时间就此停驻：它们悬停在原地，直到穹顶碎裂。
- 结算：StopAll(radius=4.5, duration=3, projectiles=true)；Preserve(radius=4.5, duration=30)；Zone(radius=4.5, bound=true, interval=0.5, hediff=MO_Time_Stasis, severity=1)

### 第 11 层

#### **岁月之尘**（dust of ages）`MO_Spell_Time_DustOfAges`
- 路径：迟暮；阶位：皇；瞄准：地点；射程：30；冷却：300s；无视视野
- 效果：宽广区域内所有敌对之物在几秒钟内老去一千年。一轮巨大的金色表盘点踞区域上空，指针飞转，表盘自身锈蚀成尘；一场尘暴席卷而过，地面开裂，被卷入其中的众生碎为尘埃，最后一阵风将尘埃带走。
- 结算：StopAll(radius=14, duration=7.2)；Age(years=1000, radius=14, kill=true)；Wear(radius=14, fraction=0.6)

#### **跃岁**（leap of years）`MO_Spell_Time_LeapOfYears`
- 路径：借时；阶位：皇；瞄准：自身；冷却：600s
- 效果：法师的法核向前推升整整一个阶段，永久生效。代价约为施法者十年寿命。
- 结算：CoreStage(stages=1)；Age(casterYears=10)

#### **千瞬**（thousand moments）`MO_Spell_Time_ThousandMoments`
- 路径：回响；阶位：皇；瞄准：目标/Enemies；射程：26；冷却：90s
- 效果：目标周身的时间停驻，一个由钟表指针构成的球体向其收拢，每一根对应一秒中的一个瞬间。随后所有指针一齐出击。
- 结算：StopAll(radius=1.5, duration=3)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)；Strike(damage=15, damageDef=Cut, armorPenetration=0.4)

### 第 12 层

#### **时光倒流**（rewind）`MO_Spell_Time_Rewind`
- 路径：回溯；阶位：神；瞄准：自身；冷却：600s
- 效果：一座巨大的时钟在施法者周围的原野上铺开，指针倒转：这场战斗的最后一分钟对施法者一方而言不曾发生。倒下的人在自己倒下的地方重新站起，身上的伤口闭合，每个人也回到半分钟前所站的位置。
- 结算：Resurrect(radius=24, maxAge=30, heal=true, sickness=false)；Heal(radius=24, amount=9999, maxAge=30, tend=true, bloodLoss=1)；Rewind(radius=24, seconds=30, allies=true, enemies=false)

#### **时停**（time stop）`MO_Spell_Time_TimeStop`
- 路径：节律；阶位：神；瞄准：自身；冷却：600s
- 效果：除施法者一方外，全地图上所有人的时间静止约十秒。一幅巨大的光之时钟横贯战场，指针指向十二；它悬停期间万物不动，表镜破碎之时，一切才从停驻之处继续。
- 结算：StopAll(duration=10, projectiles=true)

### 领域（Domain）

#### **法力领域：岁月之殿**（Mana Domain: Hall of Ages）`MO_Spell_Time_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：时间魔法的巅峰：法师的法力以「岁月之殿」的形态在其周身铺开，并随之移动。领域之内，他的每一道时间系法术都能无视视线命中领域内任意一处，施法与恢复速度增至三倍，威力提升四分之一；潜伏的敌人无所遁形，敌人行动迟缓而法师一方步伐加快，且法师的冷却再以三倍速度流逝。从法核最后阶段开启。持续半分钟，随等级提升延长并扩大范围；结束时法师的法力将全部耗尽。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 水（Water）<a id="water"></a>

### 第 1 层

#### **愈疗之水**（mending water）`MO_Spell_Water_MendingWater`
- 路径：涌泉；阶位：学徒；瞄准：目标/Allies；射程：16；冷却：4s
- 效果：水在伤口处汇聚，将其闭合。
- 结算：Heal(amount=10, tend=true, tendQuality=0.5)；Zone(radius=0.9, duration=10, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

#### **水弹**（water bolt）`MO_Spell_Water_WaterBolt`
- 路径：激流；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：向单个目标射出一道水弹。激流之途的第一道法术。
- 结算：Strike(damage=9, damageDef=Blunt, armorPenetration=0.1, stagger=1, onHit=)

### 第 2 层

#### **灭火**（douse）`MO_Spell_Water_Douse`
- 路径：涌泉；阶位：学徒；瞄准：地点；射程：16；冷却：2s
- 效果：在一处地点投下一颗水球，浇灭那里正在燃烧的东西。
- 结算：Extinguish(radius=2)；Zone(radius=2, duration=30, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

#### **溪蛙召唤**（brook frog）`MO_Spell_Water_WaterSpray`
- 路径：潮汐；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：在指定地点召唤一只溪蛙。它向召唤者的敌人喷射水弹。它追随召唤者，并肩作战60秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_BrookFrog, count=1, duration=60, casts=MO_Spell_Water_WaterBolt, detect=14, interval=4)

### 第 3 层

#### **净化**（cleanse）`MO_Spell_Water_Cleanse`
- 路径：涌泉；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：一道清洁的低浪扫过地面，带走污秽。它冲刷过的盟友也得以洁净：感染和毒素随水流而去。
- 结算：Purge(radius=2.5, corpses=false)；Heal(radius=2.5, amount=0, cure=)

#### **水球**（aqua sphere）`MO_Spell_Water_AquaSphere`
- 路径：激流；阶位：熟练；瞄准：地点；射程：22；冷却：5s
- 效果：一颗水球在落地处炸开，浸湿大地。
- 结算：Burst(radius=1.9, damage=16, damageDef=Blunt, armorPenetration=0.15)；Extinguish(radius=1.9)；Zone(radius=1.9, duration=10, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

#### **流云掌**（flowing palm）`MO_Spell_Water_FlowingPalm`
- 路径：潮汐；阶位：学徒；瞄准：目标；射程：1.5；长度：3；施法：0.3s；冷却：8s；近身施放
- 效果：法师逼近对手，以摊开的手掌向其推去。推出去的是一道浪：它卷走法师面前的一切，却几乎不造成伤害。
- 结算：Sweep(angle=85, damage=5, damageDef=Blunt, stagger=1.5)；Knockback(angle=85, distance=3, wallStun=1.5)

### 第 4 层

#### **泉獭召唤**（spring otter）`MO_Spell_Water_TideBlade`
- 路径：水灵；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：在指定地点召唤一只泉獭。它用愈疗之水照料召唤者一方的伤者。它追随召唤者，并肩作战75秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_SpringOtter, count=1, duration=75, casts=MO_Spell_Water_MendingWater, allies=true, detect=12, interval=6)

#### **水牢**（water prison）`MO_Spell_Water_WaterPrison`
- 路径：潮汐；阶位：熟练；瞄准：目标/Enemies；射程：18；冷却：10s
- 效果：水流在目标四周闭合成一个水球，将其困在其中。
- 结算：Hediff(hediff=MO_Water_Imprisoned, duration=6, byLevel=true)

### 第 5 层

#### **甲龟召唤**（shell turtle）`MO_Spell_Water_ShellTurtle`
- 路径：水灵；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：在指定地点召唤一只甲龟。它挡在路上，用水幕遮护受伤的盟友。它追随召唤者，并肩作战90秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_ShellTurtle, count=1, duration=90, casts=MO_Spell_Water_AquaVeil, allies=true, detect=12, interval=8)

### 第 6 层

#### **水幕护罩**（aqua veil）`MO_Spell_Water_AquaVeil`
- 路径：水灵；阶位：精通；瞄准：目标/Allies；射程：16；冷却：40s
- 效果：将一名盟友包裹在水泡之中。它抵挡掷向盟友的东西，并在持续期间使其伤口愈合。
- 结算：Hediff(hediff=MO_Water_AquaVeil, duration=45)

#### **水刃长枪**（hydro lance）`MO_Spell_Water_HydroLance`
- 路径：激流；阶位：精通；瞄准：方向；射程：22；长度：22；引导≤3s；冷却：10s
- 效果：一道高压水流从施法者射向目标，切割其直线上的一切。
- 结算：Beam(interval=0.25, pulse=1, damage=5, damageDef=Cut, armorPenetration=0.7, onHit=)

### 第 8 层

#### **间歇泉**（geyser）`MO_Spell_Water_Geyser`
- 路径：激流；阶位：圣者；瞄准：地点；射程：24；冷却：15s
- 效果：目标处的地面被水浸泡、开裂、鼓起，随后一股水柱从中喷涌而出。
- 结算：Burst(radius=2.2, damage=35, damageDef=Blunt, armorPenetration=0.2)；Burst(radius=2.2, damage=5, damageDef=Stun, falloff=false)；Extinguish(radius=2.2)；Zone(radius=2.2, duration=10, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

### 第 9 层

#### **水灵召唤**（undine）`MO_Spell_Water_Undine`
- 路径：水灵；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位水灵。水之精魂：治疗召唤者一方的伤者。它追随召唤者，并肩作战60秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Undine, count=1, duration=60, casts=MO_Spell_Water_MendingWater, allies=true, detect=12, interval=5)

#### **迷雾帷幕**（mist veil）`MO_Spell_Water_MistVeil`
- 路径：潮汐；阶位：圣者；瞄准：地点；射程：22；冷却：60s
- 效果：一片空气化为乳白的区域：其中的一切既无法被看清，也无法看清外面。
- 结算：Smoke(radius=5)；Zone(radius=5, duration=30, interval=0.5, hediff=MO_Water_Misted, severity=0.5)

### 第 10 层

#### **祈雨**（rain call）`MO_Spell_Water_RainCall`
- 路径：涌泉；阶位：圣者；瞄准：地点；射程：22；冷却：240s；无视视野；需露天
- 效果：召唤雨水降落在一片田野上：火焰熄灭，作物饮足。
- 结算：Extinguish(radius=4.5)；Grow(radius=4.5, days=0.2)；Zone(radius=4.5, duration=30, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

#### **怒潮巨浪**（tidal wave）`MO_Spell_Water_TidalWave`
- 路径：激流；阶位：王；瞄准：方向；射程：26；长度：26；冷却：60s
- 效果：一面九格宽的水墙从施法者处涌向目标，在其位置溃散开来。
- 结算：Sweep(width=9, enemiesOnly=false, damage=24, damageDef=Blunt, armorPenetration=0.2, stun=1.5, onHit=)；Knockback(width=9, enemiesOnly=false, distance=6, wallStun=1.5)；Extinguish(radius=3.5)；Zone(radius=3.5, duration=15, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)

### 第 11 层

#### **液化之身**（liquid form）`MO_Spell_Water_LiquidForm`
- 路径：水灵；阶位：王；瞄准：自身；施法：0.1s；冷却：120s
- 效果：法师放松了自身的形态，化为一滩水落在原地，随后从水洼中完好地站起：他们的伤口已经愈合。
- 结算：Extinguish(radius=0.9)；Hediff(hediff=MO_Water_LiquidForm, duration=1.6)；Heal(amount=50, tend=true, tendQuality=0.6, bloodLoss=0.5)

#### **水妖马召唤**（kelpie）`MO_Spell_Water_Maelstrom`
- 路径：潮汐；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：在指定地点召唤一只水妖马。一匹践踏召唤者敌人的水马。它追随召唤者，并肩作战90秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Kelpie, count=1, duration=90)

### 第 13 层

#### **天空蝠鲼召唤**（sky manta）`MO_Spell_Water_Cataract`
- 路径：激流；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：在指定地点召唤一只天空蝠鲼。它飞在召唤者一方上空，向伤者降下愈疗之水。它追随召唤者，并肩作战100秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_SkyManta, count=1, duration=100, casts=MO_Spell_Water_MendingWater, allies=true, detect=12, interval=3)

### 第 14 层

#### **利维坦**（leviathan）`MO_Spell_Water_Leviathan`
- 路径：水灵；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：在指定地点召唤一条利维坦。一条房屋大小的海蛇：撕咬碾压敌人，并在敌人脚下唤起喷泉。它追随召唤者，并肩作战120秒，随后化回水中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Leviathan, count=1, duration=120, casts=MO_Spell_Water_Geyser, detect=14, interval=6)

#### **海啸**（tsunami）`MO_Spell_Water_Tsunami`
- 路径：激流；阶位：神；瞄准：地点；射程：34；长度：48；冷却：600s；无视视野
- 效果：一道广阔如地平线的巨浪。它从施法者身后的远方奔涌而来，漫过目标且不会停下。
- 结算：Burst(radius=16, damage=60, damageDef=Blunt, armorPenetration=0.3, spareCaster=true)；Burst(radius=16, damage=6, damageDef=Stun, spareCaster=true)；Knockback(angle=60, enemiesOnly=false, distance=8, wallStun=2)；Extinguish(radius=16)；Zone(radius=16, duration=20, hediff=MO_Water_Soaked, severity=0.2, extinguish=true)；Weather(weather=Rain, duration=1000)

### 领域（Domain）

#### **法力领域：亚特兰提斯**（Mana Domain: Atlantis）`MO_Spell_Water_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：水系法术的巅峰：法师的法力化作亚特兰提斯，铺展周身、随其同行。在其中，他们每一记水系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，法师一方缓缓愈合，敌人行动迟缓。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 风（Wind）<a id="wind"></a>

### 第 1 层

#### **风刃**（wind blade）`MO_Spell_Wind_WindBlade`
- 路径：狂风；阶位：学徒；瞄准：目标/Enemies；射程：24；施法：0.4s；冷却：1.5s
- 效果：一枚切割空气的月牙形风刃，掷向单个目标。疾风之途的第一道法术。
- 结算：Strike(damage=9, damageDef=Cut, armorPenetration=0.05)

#### **阵风**（gust）`MO_Spell_Wind_Gust`
- 路径：和风；阶位：学徒；瞄准：方向；射程：7；长度：7；引导≤2.5s；冷却：3s
- 效果：风被抛掷到施法者前方，只要持续引导便不断涌出。
- 结算：Cone(angle=40, interval=0.5, damage=1, damageDef=Blunt, pawnsOnly=true, push=1.2, stagger=0.5, onHit=)；ClearGas(radius=7)

### 第 2 层

#### **风之手**（wind's hand）`MO_Spell_Wind_WindsHand`
- 路径：微风；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：一股杯状的上升气流托起某物并将其搬运。
- 结算：MageHand

#### **疾风掌**（gale palm）`MO_Spell_Wind_GalePalm`
- 路径：和风；阶位：学徒；瞄准：目标；射程：1.5；施法：0.3s；冷却：6s；近身施放
- 效果：法师逼近对手，把摊开的手掌按在其身上。这一掌几乎不痛。掌印化作压缩的空气，把人掀飞到房间的另一头。
- 结算：Strike(damage=4, damageDef=Blunt, stagger=1)；Knockback(distance=6, wallStun=2)

### 第 3 层

#### **清新之风**（fresh air）`MO_Spell_Wind_FreshAir`
- 路径：微风；阶位：学徒；瞄准：地点；射程：16；冷却：3s
- 效果：一股干净的气流掠过房间，带走烟雾、臭气和瓦斯。
- 结算：ClearGas(radius=6)

#### **气弹**（air shot）`MO_Spell_Wind_AirShot`
- 路径：狂风；阶位：熟练；瞄准：地点；射程：26；冷却：6s
- 效果：一团拧紧的空气在落点处松开，把周围的一切向后掀翻。
- 结算：Burst(radius=2, damage=10, damageDef=Blunt, stagger=1)；Knockback(toward=Out, radius=2, distance=3, wallStun=1.5, enemiesOnly=false)

### 第 4 层

#### **顺风**（tailwind）`MO_Spell_Wind_Tailwind`
- 路径：风精；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：风助推盟友的射击：弹丸飞得更直更远。
- 结算：Hediff(hediff=MO_Wind_Tailwind, duration=60, severityByLevel=true)

#### **旋风陷阱**（whirl snare）`MO_Spell_Wind_WhirlSnare`
- 路径：和风；阶位：熟练；瞄准：目标/Enemies；射程：18；冷却：10s
- 效果：风盘绕在目标周身，把他定在所站的地方。
- 结算：Hediff(hediff=MO_Wind_WhirlSnared, duration=4.5, byLevel=true)

### 第 5 层

#### **转动风叶**（turn the vanes）`MO_Spell_Wind_TurnTheVanes`
- 路径：微风；阶位：熟练；瞄准：地点；射程：18；冷却：180s
- 效果：在风力发电机上设置稳定的定向风。
- 结算：PowerBoost(radius=2.5, duration=250, plants=)

#### **狂风长枪**（gale lance）`MO_Spell_Wind_GaleLance`
- 路径：狂风；阶位：精通；瞄准：方向；射程：28；长度：28；冷却：10s
- 效果：风被压钻成一道直线，从施法者射向目标，穿透其线上的一切。
- 结算：Sweep(width=1.5, enemiesOnly=false, damage=18, damageDef=Cut, armorPenetration=0.15)；Knockback(width=1.5, enemiesOnly=false, distance=4, wallStun=1.5)

### 第 6 层

#### **疾风披风**（gale mantle）`MO_Spell_Wind_GaleMantle`
- 路径：风精；阶位：精通；瞄准：自身；冷却：60s
- 效果：施法者周身裹挟狂风：射向他的东西都被吹偏方向。
- 结算：Hediff(hediff=MO_Wind_GaleMantle, duration=45)

### 第 7 层

#### **上升气流**（updraft）`MO_Spell_Wind_Updraft`
- 路径：狂风；阶位：圣者；瞄准：地点；射程：28；冷却：15s
- 效果：目标处的空气骤然向上冲起，卷走附近一切松散的东西。
- 结算：Burst(radius=2.2, damage=18, damageDef=Blunt, armorPenetration=0.2, stun=2.5)

#### **风墙**（wind wall）`MO_Spell_Wind_WindWall`
- 路径：和风；阶位：精通；瞄准：线段；射程：18；长度：9；冷却：20s
- 效果：一道上升气流之墙横在施法者视线前方：射向它的东西都会偏离目标。
- 结算：Zone(shape=Line, duration=20, interval=2, perCell=true, stagger=0.05)；Wall(shape=Line, duration=20)

### 第 8 层

#### **舒缓微风**（soothing breeze）`MO_Spell_Wind_SoothingBreeze`
- 路径：微风；阶位：精通；瞄准：地点；射程：16；冷却：300s
- 效果：带着花瓣的柔和微风：它降温，也安抚人心。
- 结算：Calm(radius=6, thought=MO_Wind_Soothed)；Spawn(duration=250)

#### **风精召唤**（sylph）`MO_Spell_Wind_Sylph`
- 路径：风精；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位风精。风之精魂：它的气弹把召唤者的敌人掀出掩体。它追随召唤者，并肩作战60秒，随后化回风中；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Sylph, count=1, duration=60, casts=MO_Spell_Wind_AirShot, detect=14, interval=2.5)

#### **逆风**（headwind）`MO_Spell_Wind_Headwind`
- 路径：和风；阶位：圣者；瞄准：地点；射程：22；冷却：45s
- 效果：一片区域，风朝施法者指向的方向猛烈吹刮：走进去的人无法快速前行。
- 结算：Zone(radius=4, duration=30, interval=0.5, hediff=MO_Wind_AgainstTheWind, severity=1, enemiesOnly=true)；Zone(radius=4, duration=30, interval=0.5, hediff=MO_Wind_WithTheWind, severity=1, alliesOnly=true)

### 第 9 层

#### **晴空**（clear skies）`MO_Spell_Wind_ClearSkies`
- 路径：微风；阶位：圣者；瞄准：地点；射程：22；冷却：600s；无视视野
- 效果：驱散殖民地上空的坏天气。
- 结算：Weather(weather=Clear, duration=1000)；Condition(end=)

#### **千道切割**（thousand cuts）`MO_Spell_Wind_ThousandCuts`
- 路径：狂风；阶位：王；瞄准：地点；射程：30；冷却：60s
- 效果：七格地面上的空气化为利刃，两道巨大的刃口在目标处交叉。
- 结算：Zone(radius=3.5, duration=2.3, interval=0.1, damage=1.5, damageDef=Cut)；Burst(radius=2.5, damage=24, damageDef=Cut, armorPenetration=0.25, hits=2)

### 第 10 层

#### **与风合一**（one with the wind）`MO_Spell_Wind_OneWithTheWind`
- 路径：风精；阶位：王；瞄准：自身；长度：2.5；施法：0s；冷却：90s
- 效果：法师散作一阵风，无处可寻，随后又从风中重新现身。
- 结算：Hediff(hediff=MO_Wind_Unbodied, duration=3.1)；Sweep(angle=360, damage=3, damageDef=Blunt, stagger=1.5)；Knockback(angle=360, distance=3, wallStun=1)

#### **暴风**（tempest）`MO_Spell_Wind_Tempest`
- 路径：和风；阶位：王；瞄准：地点；射程：26；引导≤15s；冷却：60s
- 效果：十格空气化为风暴，其中有龙卷风游走，只要施法者持续引导便不停歇。
- 结算：Zone(radius=5, bound=true, interval=0.5, damage=1, damageDef=Blunt, hediff=MO_Wind_Stormbound, severity=1)；Smoke(radius=5)；Barrage(bound=true, interval=0.75, radius=5, seek=0.5, effects=)

### 第 12 层

#### **龙卷风**（tornado）`MO_Spell_Wind_Tornado`
- 路径：狂风；阶位：皇；瞄准：地点；射程：32；引导≤10s；冷却：60s
- 效果：九格高的风之漏斗立在目标之上，只要施法者持续引导便不消散。
- 结算：Lance(radius=2, interval=0.25, damage=5, damageDef=Blunt, armorPenetration=0.3)；Barrage(bound=true, interval=1, radius=0, seek=0, effects=)

### 第 13 层

#### **飓风**（hurricane）`MO_Spell_Wind_Hurricane`
- 路径：狂风；阶位：神；瞄准：地点；射程：38；冷却：600s；无视视野
- 效果：一场五十格宽的风暴在头顶盘旋，风眼闭合在目标之上。
- 结算：Zone(radius=14, duration=4.4, interval=0.5, hediff=MO_Wind_Galeswept, severity=1)；Knockback(toward=Point, radius=14, distance=5, enemiesOnly=false, wallStun=1)；BreakRoof(radius=12)；Burst(radius=12, damage=180, damageDef=Blunt, armorPenetration=0.6, stun=2)；Knockback(toward=Out, radius=12, distance=5, enemiesOnly=false, wallStun=1.5)；Weather(weather=Rain, duration=300)

### 领域（Domain）

#### **法力领域：天空群岛**（Mana Domain: Sky Isles）`MO_Spell_Wind_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：风系法术的巅峰：法师的法力化作天空群岛，铺展周身、随其同行。在其中，他们每一记风系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，法师一方奔跑更快，敌人的瞄准被搅乱。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)


## 木（Wood）<a id="wood"></a>

### 第 1 层

#### **幼芽精召唤**（sproutling）`MO_Spell_Wood_Quicken`
- 路径：林地；阶位：学徒；瞄准：地点；射程：12；冷却：30s
- 效果：在指定地点召唤一只幼芽精。它喂给召唤者一方伤者愈合的树液。它追随召唤者，并肩作战60秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Sproutling, count=1, duration=60, casts=MO_Spell_Wood_HealingSap, allies=true, detect=12, interval=8)

#### **木桩**（wood stake）`MO_Spell_Wood_WoodStake`
- 路径：棘刺；阶位：学徒；瞄准：目标/Enemies；射程：20；冷却：1.5s
- 效果：一支削尖的木桩掷向单个目标。荆棘之途的第一道法术。
- 结算：Strike(damage=10, damageDef=Stab, armorPenetration=0.3)

### 第 2 层

#### **根须缠缚**（root snare）`MO_Spell_Wood_RootSnare`
- 路径：密丛；阶位：学徒；瞄准：目标/Enemies；射程：18；冷却：10s
- 效果：树根自目标脚边的地面迸出，将其缠住。
- 结算：Hediff(hediff=MO_Wood_Rooted, duration=8, byLevel=true)

### 第 3 层

#### **木材收获**（timber harvest）`MO_Spell_Wood_TimberHarvest`
- 路径：林地；阶位：学徒；瞄准：地点；射程：14；冷却：90s
- 效果：三根原木自地底涌出：为殖民地备下的木材。
- 结算：Make(count=25)

#### **棘丛狼召唤**（bramble wolf）`MO_Spell_Wood_SeedPod`
- 路径：棘刺；阶位：熟练；瞄准：地点；射程：14；冷却：40s
- 效果：在指定地点召唤一只棘丛狼。一头由树皮与棘丛化作的狼，追猎召唤者的敌人。它追随召唤者，并肩作战75秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_BrambleWolf, count=1, duration=75)

#### **根须之拳**（root fist）`MO_Spell_Wood_RootFist`
- 路径：密丛；阶位：学徒；瞄准：目标；射程：1.5；施法：0.3s；冷却：8s；近身施放
- 效果：法师的手臂在一瞬间化为木材，其掌化作四条树根，缠住面前之人并将其定在原地。
- 结算：Strike(damage=12, damageDef=Blunt, stun=2.5)

### 第 4 层

#### **再生**（regrowth）`MO_Spell_Wood_Regrowth`
- 路径：树妖；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：12s
- 效果：藤蔓缠绕一名盟友或施法者：其最重的伤口立即闭合，流血止住，并在十秒内持续治愈。它只治愈伤口：无法让失去的肢体重生，也无法去除疤痕。
- 结算：Heal(amount=8, tend=true, tendQuality=0.5)；Hediff(hediff=MO_Wood_Regrowing, duration=10, byLevel=true)

### 第 5 层

#### **愈合树液**（healing sap）`MO_Spell_Wood_HealingSap`
- 路径：林地；阶位：熟练；瞄准：目标/Allies；射程：14；冷却：20s
- 效果：三条树根在一名盟友上方汇聚，滴下一滴树液：它闭合其数处伤口，并如一顿丰盛的餐食般喂养。
- 结算：Feed(nutrition=0.9)；Heal(amount=0, cure=)

#### **苔背熊召唤**（mossback bear）`MO_Spell_Wood_TimberLance`
- 路径：棘刺；阶位：精通；瞄准：地点；射程：15；冷却：60s
- 效果：在指定地点召唤一头苔背熊。一头树皮与苔藓构成的重熊，坚守战线。它追随召唤者，并肩作战90秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_MossbackBear, count=1, duration=90)

### 第 6 层

#### **木墙**（timber wall）`MO_Spell_Wood_TimberWall`
- 路径：密丛；阶位：精通；瞄准：地点；射程：18；冷却：25s
- 效果：一道木制栅墙自施法者视线前方迸起并矗立不移：一堵真实的原木之墙，直到被砍倒或烧毁为止。
- 结算：Wall(shape=Across, length=7, duration=45)

### 第 7 层

#### **活木居所**（living lodge）`MO_Spell_Wood_LivingLodge`
- 路径：林地；阶位：精通；瞄准：地点；射程：16；施法：4s；冷却：300s
- 效果：一栋由活木构成的居所自地底涌出。
- 结算：Wall(shape=Room, radius=2, door=MO_Wood_LodgeDoor, roof=true)；Terrain(terrain=WoodPlankFloor, radius=2)

#### **棘花绽放**（thornbloom）`MO_Spell_Wood_Thornbloom`
- 路径：棘刺；阶位：圣者；瞄准：地点；射程：24；冷却：20s
- 效果：一枚树皮花苞自目标下方窜起、鼓胀，随后炸裂成一片木桩之星。
- 结算：Burst(radius=2.5, damage=50, damageDef=Stab, armorPenetration=0.3)；Knockback(toward=Out, radius=2.5, distance=1.5, enemiesOnly=false)；Spawn(duration=5)

### 第 8 层

#### **树妖召唤**（dryad）`MO_Spell_Wood_Dryad`
- 路径：树妖；阶位：圣者；瞄准：地点；射程：14；冷却：90s
- 效果：在指定地点召唤一位树妖。森林之魂：向召唤者的敌人投掷木桩。它追随召唤者，并肩作战60秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Dryad, count=1, duration=60, casts=MO_Spell_Wood_WoodStake, detect=14, interval=4)

#### **沉睡花**（slumber bloom）`MO_Spell_Wood_SlumberBloom`
- 路径：密丛；阶位：圣者；瞄准：地点；射程：22；冷却：60s
- 效果：巨大的丁香色花朵在区域上空绽放，吸入其花粉的人会感到沉重并沉沉睡去。
- 结算：Zone(radius=4, duration=16, interval=0.5, hediff=MO_Wood_Slumber, severity=0.1)

### 第 9 层

#### **唤起树林**（raise grove）`MO_Spell_Wood_RaiseGrove`
- 路径：林地；阶位：圣者；瞄准：地点；射程：18；冷却：180s
- 效果：一片幼树林自贫瘠的地面上生长而出。
- 结算：Plant(plants=, count=8, radius=4, growth=0.5, wipe=true)

#### **木龙召唤**（wood dragon）`MO_Spell_Wood_WoodDragon`
- 路径：棘刺；阶位：王；瞄准：地点；射程：18；冷却：120s
- 效果：在指定地点召唤一条木龙。一条活树干编成的长龙。它追随召唤者，并肩作战90秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_WoodDragon, count=1, duration=90)

### 第 10 层

#### **森林之心**（heart of the forest）`MO_Spell_Wood_HeartOfTheForest`
- 路径：树妖；阶位：王；瞄准：自身；冷却：120s
- 效果：法师化身为一棵巨大的老树；站在树下的所有人皆受到庇护并逐渐痊愈。
- 结算：Hediff(hediff=MO_Wood_HeartForm, duration=12, byLevel=true)；Hediff(hediff=MO_Mana_Silenced, duration=12, byLevel=true)；Heal(radius=5, amount=6, tend=true, tendQuality=0.5)；Roof(radius=5, duration=12, roof=RoofConstructed)

#### **深邃森林**（deep forest）`MO_Spell_Wood_DeepForest`
- 路径：密丛；阶位：王；瞄准：地点；射程：26；冷却：120s
- 效果：一片森林自十二格广的地面迸发而出。
- 结算：Burst(radius=6, damage=25, damageDef=Crush, armorPenetration=0.2, stun=1.5)；Plant(plants=, count=16, radius=6, growth=0.3, wipe=true)

### 第 12 层

#### **食人花召唤**（maneater）`MO_Spell_Wood_Maneater`
- 路径：棘刺；阶位：皇；瞄准：地点；射程：20；冷却：150s
- 效果：在指定地点召唤一株食人花。一株在召唤处扎根的巨型捕蝇草：从不动，远距诱捕敌人，并啮咬任何靠近者。它追随召唤者，并肩作战100秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Maneater, count=1, duration=100, casts=MO_Spell_Wood_RootSnare, detect=14, interval=5)

### 第 13 层

#### **巨鹿召唤**（greatstag）`MO_Spell_Wood_Greatstag`
- 路径：树妖；阶位：神；瞄准：地点；射程：22；冷却：240s
- 效果：在指定地点召唤一头巨鹿。一头鹿角中藏着森林的巨大雄鹿：荆棘在其召唤者的敌人脚下绽放。它追随召唤者，并肩作战120秒，随后化回活木；被击倒时，它会立刻消散。
- 结算：Summon(kind=MO_Summon_Greatstag, count=1, duration=120, casts=MO_Spell_Wood_Thornbloom, detect=14, interval=6)

#### **世界树**（world tree）`MO_Spell_Wood_WorldTree`
- 路径：棘刺；阶位：神；瞄准：地点；射程：34；冷却：600s；无视视野
- 效果：一棵山丘大小的巨树在数秒内从目标处生长成形。它的根系穿透周遭十二格内的所有事物。
- 结算：Burst(radius=12, damage=70, damageDef=Crush, armorPenetration=0.3, stun=4, spareCaster=true, onHit=)；Grow(radius=12, days=2)；Thought(thought=MO_Wood_UnderTheWorldTree, radius=16)

### 领域（Domain）

#### **法力领域：伊甸园**（Mana Domain: Eden）`MO_Spell_Wood_ManaDomain`
- 路径：领域；阶位：神；瞄准：自身；施法：3s；冷却：1000s
- 效果：活木系法术的巅峰：法师的法力化作伊甸园，铺展周身、随其同行。在其中，他们每一记活木系法术都可在无视线的情况下命中领域内任何位置，施放与恢复快三倍，威力加四分之一；隐身的敌人无所遁形，根须缠得敌人迟缓，法师一方则缓缓愈合。自法核最后阶段开启。持续半分钟，随等级提升持续更久、范围更广；领域结束时，法师的法力一空。每日一次。
- 结算：ManaDomain(radius=14, duration=30)

