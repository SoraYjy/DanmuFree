#!/usr/bin/env bash
# v2.0.0 验收构建：产出 debug/ 下的可运行实例（DanmuFreeDebug.exe），验收时用户从这里双击打开。
# 与正式应用完全隔离（CLAUDE.md「v2.0.0 开发隔离」）：
#   - exe 改名 DanmuFreeDebug.exe：与正式的 DanmuFree.exe 双开互不干扰，taskkill 永不误伤正式实例
#   - 数据目录 %AppData%/DanmuFree-debug：settings/log 独立（首次启动自动从正式版复制 settings.json）
#   - 窗口标题带 [DEBUG]
# 用法：./pack-debug.sh [node.exe 路径]   （参数语义同 pack.sh）
set -e
cd "$(dirname "$0")"

OUT=debug
VERSION=2.0.0-dev

# 定位 node.exe（抖音签名 / Edge 朗读 sidecar 用，随包分发）。查找逻辑与 pack.sh 相同。
NODE_SRC="${1:-}"
if [ -z "$NODE_SRC" ]; then
  for c in \
    "/c/Program Files/nodejs/node.exe" \
    "/c/Program Files (x86)/nodejs/node.exe" \
    "$PROGRAMFILES/nodejs/node.exe" \
    "$LOCALAPPDATA/Programs/node/node.exe"; do
    [ -f "$c" ] && NODE_SRC="$c" && break
  done
fi
if [ -z "$NODE_SRC" ] && command -v node >/dev/null 2>&1; then
  r="$(command -v node)"; [ -f "$r" ] && NODE_SRC="$r"
  [ -z "$NODE_SRC" ] && [ -f "${r}.exe" ] && NODE_SRC="${r}.exe"
fi
[ -f "$NODE_SRC" ] || { echo "找不到 node.exe。请运行：./pack-debug.sh <node.exe 路径>"; exit 1; }
echo "node.exe 源：$NODE_SRC"

# 只杀验收实例（上次验收可能还开着，锁文件）；正式的 DanmuFree.exe 严禁动——用户可能直播使用中。
taskkill //F //IM DanmuFreeDebug.exe >/dev/null 2>&1 || true

echo "[1/3] publish（验收实例 · self-contained · single-file · win-x64 · v$VERSION）..."
rm -rf "$OUT"
# 不带 -p:ProdBuild → csproj 默认走验收变体（DanmuFreeDebug.exe + DEBUG_VARIANT）。
dotnet publish src/DanmuFree.App -c Release -r win-x64 --self-contained \
  -p:PublishSingleFile=true -p:Version=$VERSION -o "$OUT"

echo "[2/3] 复制 node.exe + 完整 sign/ + edge/（防 Content glob 漏拷 node_modules）..."
mkdir -p "$OUT/node"
cp "$NODE_SRC" "$OUT/node/node.exe"
rm -rf "$OUT/sign"; cp -r "src/DanmuFree.App/sign" "$OUT/"
rm -rf "$OUT/edge"; cp -r "src/DanmuFree.App/edge" "$OUT/"
SIG=$("$OUT/node/node.exe" "$OUT/sign/sign_runner.js" d41d8cd98f00b204e9800998ecf8427e 2>/dev/null)
[ -n "$SIG" ] && echo "  签名自检 OK（X-Bogus=$SIG）" || { echo "  签名自检失败（sign/ 或 node 有误）"; exit 1; }
"$OUT/node/node.exe" -e "require('./$OUT/edge/node_modules/ws')" 2>/dev/null \
  && echo "  Edge TTS 自检 OK（edge/edge_tts_runner.js + ws 就绪）" \
  || { echo "  Edge TTS 自检失败（edge/ 或 ws 缺失）"; exit 1; }

echo "[3/3] 完成。"
echo "产出：$OUT/  （$(du -sh "$OUT" | cut -f1)）"
echo "  验收：双击 $OUT/DanmuFreeDebug.exe（标题带 [DEBUG]；数据在 %AppData%/DanmuFree-debug，与正式版隔离）"
