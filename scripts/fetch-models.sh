#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
MODELS_DIR="${RUEN_MODELS_DIR:-$ROOT_DIR/models}"

XENOVA_BASE="https://huggingface.co/Xenova"
HELSINKI_BASE="https://huggingface.co/Helsinki-NLP"

download() {
  local url="$1"
  local target="$2"
  mkdir -p "$(dirname "$target")"
  if [[ -s "$target" ]]; then
    echo "  уже есть: ${target#"$ROOT_DIR"/}"
    return
  fi
  echo "  загрузка: ${target#"$ROOT_DIR"/}"
  local tmp="$target.part"
  curl -fL --retry 3 --retry-delay 2 --connect-timeout 30 "$url" -o "$tmp"
  mv "$tmp" "$target"
}

fetch_direction() {
  local source="$1"
  local target_lang="$2"
  local name="opus-mt-$source-$target_lang"
  local dir="$MODELS_DIR/$name"

  echo "Модель $name"
  mkdir -p "$dir/onnx"

  for file in config.json generation_config.json source.spm target.spm tokenizer_config.json; do
    download "$XENOVA_BASE/$name/resolve/main/$file" "$dir/$file"
  done

  download "$HELSINKI_BASE/$name/resolve/main/vocab.json" "$dir/vocab.json"
  download "$XENOVA_BASE/$name/resolve/main/onnx/encoder_model_quantized.onnx" "$dir/onnx/encoder_model_quantized.onnx"

  local merged_marker="$dir/onnx/.decoder-merged-v1"
  if [[ ! -f "$merged_marker" ]]; then
    rm -f "$dir/onnx/decoder_model_quantized.onnx"
  fi
  download "$XENOVA_BASE/$name/resolve/main/onnx/decoder_model_merged_quantized.onnx" "$dir/onnx/decoder_model_quantized.onnx"
  touch "$merged_marker"
}

echo "Каталог моделей: $MODELS_DIR"
fetch_direction ru en
fetch_direction en ru
fetch_direction mul en
fetch_direction en mul

echo
echo "Готово. Проверка файлов:"
find "$MODELS_DIR" -maxdepth 3 -type f -printf '  %10s  %P\n' | sort -k2
