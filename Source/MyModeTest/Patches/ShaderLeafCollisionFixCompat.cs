using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Verse;
using Waylith.Rendering;

namespace MyModeTest
{
    /// <summary>
    /// Waylith ShaderSourceLoader 叶文件名回退冲突修复（软兼容）。
    /// Waylith 的 TryResolveInRoot 在优先 Mod 的 Shaders 根目录找不到相对路径时，会按叶文件名（Path.GetFileName）
    /// 在该根目录递归索引中兜底匹配，导致后加载 Mod 的 <c>子目录/Screen.vert.glsl</c> 被解析成排在前面的 Mod 里
    /// 任意子目录下同名的 Screen.vert.glsl（例如 MotherShip 的 NMC/Screen.vert.glsl 覆盖掉了 Ariandel Library 的
    /// NightInvaderArrival/Screen.vert.glsl），进而引发 ShaderDef stageInterfaceErrors 红字及实际渲染用错顶点着色器。
    /// 这里在 ShaderDefRegistry.Register(ShaderDef) 构造 Waylith Shader 前，对「本 Mod 自有 Shaders 目录内确实存在、
    /// 但引擎当前路径解析却落到了别的文件」的情况，改写为绝对路径（Path.Combine 遇到绝对路径原样返回，绕开叶名兜底）。
    /// </summary>
    public static class ShaderLeafCollisionFixCompat
    {
        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null)
                return;

            try
            {
                MethodInfo regMethod = AccessTools.Method(typeof(ShaderDefRegistry), "Register", new Type[] { typeof(ShaderDef) });
                if (regMethod == null)
                    return;
                harmony.Patch(regMethod, prefix: new HarmonyMethod(typeof(ShaderLeafCollisionFixCompat), nameof(Prefix)));
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Shader 叶名冲突兼容补丁失败：" + ex.Message);
            }
        }

        public static void Prefix(ShaderDef def)
        {
            if (def == null || def.shaderProgram == null || def.modContentPack == null)
                return;

            try
            {
                def.shaderProgram.vertexShaderFileName = FixPath(def, def.shaderProgram.vertexShaderFileName);
                def.shaderProgram.fragmentShaderFileName = FixPath(def, def.shaderProgram.fragmentShaderFileName);
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Shader 路径叶名冲突修正异常（" + def.defName + "）：" + ex.Message);
            }
        }

        private static string FixPath(ShaderDef def, string relPath)
        {
            if (string.IsNullOrWhiteSpace(relPath) || Path.IsPathRooted(relPath))
                return relPath;

            string ownFullPath = null;
            string relOs = relPath.Replace('/', Path.DirectorySeparatorChar);
            foreach (string folder in def.modContentPack.foldersToLoadDescendingOrder)
            {
                string candidate = Path.Combine(folder, "Shaders", relOs);
                if (File.Exists(candidate))
                {
                    ownFullPath = Path.GetFullPath(candidate);
                    break;
                }
            }

            // 本 Mod 目录内没有该相对路径文件（属于跨 Mod 引用或引擎内置着色器）时不干预
            if (ownFullPath == null)
                return relPath;

            string resolved = null;
            try
            {
                resolved = ShaderSourceLoader.ResolveShaderPath(relPath);
            }
            catch
            {
                // ResolveShaderPath 找不到时会抛 FileNotFoundException，视为解析异常需要修正
            }

            if (resolved != null && string.Equals(Path.GetFullPath(resolved), ownFullPath, StringComparison.OrdinalIgnoreCase))
                return relPath;

            Log.Message("[myModeTest] ShaderDef 叶名冲突修正：" + def.defName + " 的 " + relPath +
                        " 被解析到 " + (resolved ?? "<未找到>") + "，已改用本 Mod 文件 " + ownFullPath);
            return ownFullPath;
        }
    }
}
