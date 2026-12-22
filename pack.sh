#!/usr/bin/env bash
# 打包「绿色文件夹」分发版：self-contained 单文件 exe + 打包 node.exe。
# 产出 dist/DanmuFree/，双击 DanmuFree.exe 即用 —— 用户无需装 .NET / Node。
#
# 用法：
#   ./pack.sh                   # 自动找本机 node.exe
#   ./pack.sh /path/to/node.exe # 指定 node.exe（standalone，可从 nodejs.org 下载 Windows Binary）
set -e
cd "$(dirname "$0")"

OUT=dist/DanmuFree

# 定位 node.exe（抖音签名用，随包分发）。优先用第 1 个参数；否则按常见安装位置查找；
# 仍找不到时从 PATH 里的 node 解析。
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
[ -f "$NODE_SRC" ] || { echo "找不到 node.exe。请运行：./pack.sh <node.exe 路径>（从 https://nodejs.org 下载 Windows Binary 即得）"; exit 1; }
echo "node.exe 源：$NODE_SRC"

echo "[1/3] publish（self-contained · single-file · win-x64）..."
rm -rf "$OUT"
# -p:ProdBuild=true：正式实例（DanmuFree.exe + %AppData%\DanmuFree）。默认构建是验收实例
# （DanmuFreeDebug.exe + DanmuFree-debug），见 pack-debug.sh 与 CLAUDE.md「v2.0.0 开发隔离」。
dotnet publish src/DanmuFree.App -c Release -r win-x64 --self-contained \
  -p:PublishSingleFile=true -p:ProdBuild=true -o "$OUT"

echo "[2/3] 复制 node.exe + 完整 sign/ + 验证签名..."
mkdir -p "$OUT/node"
cp "$NODE_SRC" "$OUT/node/node.exe"
# dotnet publish 的 Content glob（sign\**）偶尔漏拷 node_modules 个别文件（实测漏
# jsdom/.../CSSStyleProperties.js、mdn-data/css/properties.json），导致 jsdom 加载失败、
# 抖音签名不可用。这里用源目录完整覆盖 sign/，再跑签名自检兜底。
rm -rf "$OUT/sign"
cp -r "src/DanmuFree.App/sign" "$OUT/"
SIG=$("$OUT/node/node.exe" "$OUT/sign/sign_runner.js" d41d8cd98f00b204e9800998ecf8427e 2>/dev/null)
[ -n "$SIG" ] && echo "  签名自检 OK（X-Bogus=$SIG）" || { echo "  签名自检失败（sign/ 或 node 有误）"; exit 1; }
# Edge TTS sidecar（.NET 直连被 MS 按 TLS 指纹拦 403，合成走 node）：完整覆盖 edge/，
# 同样防 Content glob 漏拷 node_modules；自检 require('ws') 可加载（离线、不联网）。
rm -rf "$OUT/edge"
cp -r "src/DanmuFree.App/edge" "$OUT/"
"$OUT/node/node.exe" -e "require('./$OUT/edge/node_modules/ws')" 2>/dev/null \
  && echo "  Edge TTS 自检 OK（edge/edge_tts_runner.js + ws 就绪）" \
  || { echo "  Edge TTS 自检失败（edge/ 或 ws 缺失）"; exit 1; }

echo "[3/3] 完成。"
echo "产出：$OUT  （$(du -sh "$OUT" | cut -f1)）"
echo "  双击 $OUT/DanmuFree.exe 即用（无需安装 .NET / Node）"
echo "  分发：把整个 DanmuFree 文件夹打成 zip 发给用户即可"
