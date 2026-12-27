"""Read one user-opened Genshin character page through Android accessibility.

No taps, network requests, storage access or account information. The UI tree
and optional lock-icon pixels are kept in memory and never written to disk.
"""
import io
import json
import math
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

from PIL import Image

PACKAGE = "com.mihoyo.hyperion"
ACTIVITY = r"\bu\d+ com\.mihoyo\.hyperion/[\w.]*MiHoYoWebActivity\b"
LEVEL = re.compile(r"Lv\.\s*(\d{1,3})", re.I)
VALUE = re.compile(r"(?:\d{1,5}(?:\.\d{1,2})?%?)")
STATS = {
    "攻击力", "攻击力百分比", "防御力", "防御力百分比", "生命值", "生命值百分比",
    "元素精通", "元素充能效率", "暴击率", "暴击伤害", "治疗加成", "物理伤害加成",
    *(e + "元素伤害加成" for e in "火水风雷草冰岩"),
}
PARTS = ("生之花", "死之羽", "时之沙", "空之杯", "理之冠")
PIECES = {name: (int(code), i) for code, group in json.loads(
    Path(__file__).with_name("artifact-names.json").read_text(encoding="utf-8")
).items() for i, name in enumerate(group) if name}


class PageError(Exception):
    """A user-readable instruction without any captured data."""


def adb_path():
    folders = [Path(os.environ.get("LOCALAPPDATA", "")) / "Android/sdk/platform-tools"]
    for env in ("ANDROID_HOME", "ANDROID_SDK_ROOT", "ProgramFiles", "ProgramFiles(x86)"):
        folders.append(Path(os.environ.get(env, "")) / "platform-tools")
    folders += [Path(p.strip('"')) for p in os.get_exec_path()]
    for folder in folders:
        if folder.is_absolute() and not folder.drive.startswith("\\") and (folder/"adb.exe").is_file():
            return str(folder/"adb.exe")
    raise PageError("找不到 adb.exe。请先安装 Android SDK 平台工具，并在电脑上连接已授权的手机。")


def connect():
    tool = adb_path()

    def execute(*args):
        result = subprocess.run([tool, *args], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                                stderr=subprocess.DEVNULL, timeout=18, creationflags=subprocess.CREATE_NO_WINDOW)
        if result.returncode:
            raise PageError("无法读取手机。请检查无线调试连接并解锁手机。")
        return result.stdout

    devices = [m[1] for line in execute("devices", "-l").decode("utf-8", "replace").splitlines()
               if (m := re.search(r"^\S+\s+device\s+.*\btransport_id:(\d+)\b", line))]
    if len(devices) != 1:
        raise PageError("请只连接一台已授权的 Android 手机。当前可用设备数为 " + str(len(devices)) + "。")
    return lambda *args: execute("-t", devices[0], *args)


def check_screen(call):
    current = call("shell", "dumpsys window | grep -m 1 mCurrentFocus").decode("utf-8", "replace")
    if not re.search(ACTIVITY, current):
        raise PageError("请解锁手机，打开米游社的「原神 → 我的角色 → 角色详情」，并保持在前台。")


def labels_from_xml(data):
    start, end = data.find(b"<hierarchy"), data.rfind(b"</hierarchy>")
    if start < 0 or end < 0 or end-start > 4_000_000:
        raise PageError("手机页面正在切换或尚未加载，请等页面稳定后再读。")
    doc = ET.fromstring(data[start:end+12])
    labels, bounds = [], []
    # The header can contain shortcuts with the same names as the sections
    # below the equipment. They are not the end of the character data.
    sections = ("角色详情", "角色属性", "武器", "圣遗物")
    section = 0
    gear_seen = False
    for node in doc.iter("node"):
        if node.get("package") != PACKAGE or node.get("password") == "true" or "EditText" in node.get("class",""):
            continue
        text = (node.get("text") or node.get("content-desc") or "").strip().replace("\xa0"," ")
        if text in ("登录", "验证码", "扫码登录", "安全验证", "获取验证码"):
            raise PageError("当前页面要求登录或验证，请在手机上完成后再打开角色详情。")
        if section == 0 and text != "角色详情":
            continue
        if section < len(sections) and text == sections[section]:
            section += 1
        elif section == len(sections) and (LEVEL.fullmatch(text) or "未装备" in text):
            gear_seen = True
        if gear_seen and text in ("角色攻略","阵容推荐","养成消耗","角色资料"):
            break
        if not text or len(text)>55 or re.search(r"\d{7,}|UID|https?://|@",text,re.I):
            continue
        labels.append(text)
        bounds.append(tuple(map(int,re.findall(r"\d+",node.get("bounds","")))))
    if section < len(sections):
        raise PageError("未读到「" + sections[section] + "」。请打开米游社单个原神角色的详情页，等装备加载完成。")
    return labels, bounds


def stat(text):
    key = re.sub(r"\s|%|％", "", text)
    return key if key in STATS else None


def numeric(text):
    return text.replace(",", "").replace("，", "").replace("％","%").strip()


def artifact(name, level, fields):
    code, pos = PIECES[name]
    if not 0 <= level <= 20:
        raise PageError("「" + name + "」的等级无法识别，请检查详情页。")
    attributes = []
    i = 0
    while i < len(fields):
        key = stat(fields[i])
        if not key:
            i += 1
            continue
        i += 1
        values = []
        # A small number immediately before a value is the roll counter.
        while i < len(fields) and VALUE.fullmatch(numeric(fields[i])):
            values.append(numeric(fields[i]))
            i += 1
        if not values or len(values)>2 or (len(values)==2 and not re.fullmatch(r"[0-5]",values[0])):
            raise PageError("「" + name + "」的词条有歧义，请在手机上展开圣遗物后重新读取。")
        attributes.append([None, key, values[-1]])
    if not 1 <= len(attributes) <= 5 or (level >= 16 and len(attributes) < 5):
        raise PageError("「" + name + "」的主副词条不完整，请等待页面载入。")
    return dict(position=PARTS[pos], pos=pos+1, set=code, name=name, level=level,
                main=attributes[0], subs=attributes[1:])


def parse(values):
    top = values.index("角色属性")
    gear = values.index("武器",top)
    relic = values.index("圣遗物",gear)
    levels = [i for i in range(top) if LEVEL.fullmatch(values[i])]
    if len(levels)!=1 or levels[0]<2:
        raise PageError("无法确定角色等级，请停留在单个角色详情页。")
    index = levels[0]
    name = values[index-1]
    if not re.fullmatch(r"[\u3400-\u9fff·A-Za-z]{1,18}", name):
        raise PageError("角色名无法识别，请切换到其他角色或使用公开展柜。")
    level = int(LEVEL.fullmatch(values[index])[1])
    if not 1<=level<=100:
        raise PageError("角色等级超出支持范围。")
    # The isolated first number is friendship, not constellation.
    numbers = [int(x) for x in values[index+1:top] if re.fullmatch(r"[0-9]{1,2}", x)]
    friendship = any("好感度" in x for x in values[index+1:top])
    levels = numbers[1:4] if friendship and len(numbers)>=4 and numbers[0]<=10 else []
    if len(levels)!=3 or not all(1<=v<=15 for v in levels):
        levels = [None]*3
    wl = next((i for i in range(gear+1,relic) if LEVEL.fullmatch(values[i])),None)
    if wl is None or wl<gear+2 or not re.fullmatch(r"[\u3400-\u9fff·「」『』A-Za-z0-9. －\-]{1,28}",values[wl-1]):
        raise PageError("未读到已装备武器，请等待页面加载完成。")
    refine = values[wl-2]
    weapon = dict(name=values[wl-1], level=int(LEVEL.fullmatch(values[wl])[1]),
                  affix_level=int(refine) if re.fullmatch("[1-5]",refine) else None)
    if not 1<=weapon["level"]<=90:
        raise PageError("武器等级无法识别。")
    markers = [i for i in range(relic+1,len(values)) if LEVEL.fullmatch(values[i])]
    pieces, positions = [], set()
    for i,next_index in zip(markers,markers[1:]+[len(values)+1]):
        piece = values[i-1]
        if piece not in PIECES:
            raise PageError("存在无法识别的圣遗物部件。为保护原配装，已停止本次读取。")
        item = artifact(piece,int(LEVEL.fullmatch(values[i])[1]),values[i+1:next_index-1])
        if item["pos"] in positions:
            raise PageError("发现重复的圣遗物部位，请检查手机页面。")
        positions.add(item["pos"])
        pieces.append(item)
    if not pieces and not any("未装备" in t for t in values[relic:]):
        raise PageError("尚未读到圣遗物，请检查装备是否已经加载。")
    return dict(name=name, level=level, actived_constellation_num=None, talentLevels=levels,
                weapon=weapon, relics=pieces), index-1

# Positions are fractions of the portrait page width, relative to the
# character name. They are only hints. Require six matching icon shapes.
ICONS = ((1225,887), (1294,764), (1333,634), (1333,495), (1294,365), (1225,242))


def constellation(image, name_y):
    width, height = image.size
    if width<540 or name_y<.66*width or name_y>height:
        return None
    factor = width/1440
    pixels = image.load()
    result = []
    for x, distance in ICONS:
        def at(dx, dy):
            return min(pixels[round((x+dx)*factor), round(name_y+(dy-distance)*factor)][:3])
        # Lit constellations have a bright circular border. A locked icon
        # contains the two white sides of a padlock and a dark keyhole.
        halo = sum(max(at(r*math.cos(a),r*math.sin(a)) for r in range(37,45))>157
                   for a in (k*math.pi/12 for k in range(24)))
        lock = sum(at(i,j)>158 for i in (-12,-9,-7,7,9,12) for j in (0,4,8,12,15))
        hole = sum(at(0,j)<155 for j in range(3,12))
        if halo>=15 and lock<23:
            result.append(True)
        elif lock>=24 and hole>=5 and halo<=5:
            result.append(False)
        else:
            return None
    if result != sorted(result,reverse=True):
        return None
    return sum(result)


def capture(call):
    check_screen(call)
    tree = call("exec-out","uiautomator","dump","/dev/tty")
    values, bounds = labels_from_xml(tree)
    row, index = parse(values)
    check_screen(call)
    if len(bounds[index])==4 and bounds[index][1]>0:
        name_y=(bounds[index][1]+bounds[index][3])/2
        try:
            data = call("exec-out","screencap","-p")
            check_screen(call)
            with Image.open(io.BytesIO(data)) as image:
                if image.mode in ("RGB","RGBA"):
                    row["actived_constellation_num"] = constellation(image,name_y)
        except (OSError, ValueError, IndexError):
            pass  # Unrecognizable lock icons require manual confirmation.
    return row


def main():
    try:
        data = {"type":"page", "data": capture(connect())}
    except PageError as err:
        data = {"type":"error", "data":str(err)}
    except subprocess.TimeoutExpired:
        data = {"type":"error", "data":"读取超时，请检查手机是否已连接并停留在详情页。"}
    except Exception:
        data = {"type":"error", "data":"当前页面格式无法读取。请使用米游社中文版，并在详情页加载完成后重试。"}
    print(json.dumps(data, ensure_ascii=True),flush=True)


if __name__ == "__main__":
    main()
