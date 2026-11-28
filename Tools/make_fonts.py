#!/usr/bin/env python3
# tako:run python3 Tools/make_fonts.py <NotoSansJP[wght].ttf> <NotoSansMono[wdth,wght].ttf>
# ゲームで使う文字だけに絞ったフォントを作り、Assets/TypingRocket/Fonts/ に置く（fontTools が必要）
# 元のフォント: https://github.com/google/fonts/tree/main/ofl/notosansjp , .../ofl/notosansmono （SIL OFL 1.1）
# 文字を足した（C# の文言を変えた）ときは作り直し、Unity で Tools > Typing Rocket > Setup Project を実行する
import glob
import re
import os
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'Assets', 'TypingRocket', 'Fonts')


def main(jp_var, mono_var):
    chars = set(chr(c) for c in range(0x20, 0x7f))
    # 画面に出る文字 = C# の文字列リテラルの中の文字（コメントは除く）
    for f in glob.glob(os.path.join(ROOT, 'Assets', 'TypingRocket', 'Core', '**', '*.cs'), recursive=True) + \
            glob.glob(os.path.join(ROOT, 'Assets', 'TypingRocket', 'Game', '**', '*.cs'), recursive=True):
        with open(f, encoding='utf-8') as fh:
            src = re.sub(r'//[^\n]*', '', fh.read())
        for m in re.finditer(r'"((?:[^"\\\n]|\\.)*)"', src):
            chars |= {ch for ch in m.group(1) if ord(ch) > 0x7e}
        for m in re.finditer(r"'(.)'", src):
            if ord(m.group(1)) > 0x7e:
                chars.add(m.group(1))
    # Unity のフォントアセット（静的アトラス）に入れる文字の一覧
    with open(os.path.join(OUT, 'chars.txt'), 'w', encoding='utf-8') as fh:
        fh.write(''.join(sorted(chars)))
    with tempfile.TemporaryDirectory() as tmp:
        text = os.path.join(tmp, 'chars.txt')
        with open(text, 'w', encoding='utf-8') as fh:
            fh.write(''.join(sorted(chars)))
        for weight, name in ((400, 'NotoSansJP-Regular.ttf'), (700, 'NotoSansJP-Bold.ttf')):
            inst = os.path.join(tmp, f'jp-{weight}.ttf')
            subprocess.check_call([sys.executable, '-m', 'fontTools.varLib.instancer', jp_var, f'wght={weight}',
                                   '--update-name-table', '-o', inst, '-q'])
            subprocess.check_call([sys.executable, '-m', 'fontTools.subset', inst, f'--text-file={text}',
                                   "--layout-features=*", f'--output-file={os.path.join(OUT, name)}'])
        inst = os.path.join(tmp, 'mono.ttf')
        subprocess.check_call([sys.executable, '-m', 'fontTools.varLib.instancer', mono_var, 'wght=400', 'wdth=100', '-o', inst, '-q'])
        subprocess.check_call([sys.executable, '-m', 'fontTools.subset', inst, '--unicodes=U+0020-007E,U+00A5,U+2014',
                               "--layout-features=*", f'--output-file={os.path.join(OUT, "NotoSansMono-Regular.ttf")}'])
    print(f'{len(chars)} chars -> {OUT}')


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit(__doc__ or 'usage: make_fonts.py <NotoSansJP[wght].ttf> <NotoSansMono[wdth,wght].ttf>')
    main(sys.argv[1], sys.argv[2])
