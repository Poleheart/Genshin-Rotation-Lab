"""One request per process. Keep the SDK session in memory and emit only display data."""
import asyncio
import base64
import io
import json
import logging
import os
import re
import sys
import threading
from contextlib import contextmanager

import aiohttp
import genshin
from PIL import ImageShow

logging.disable(logging.CRITICAL)


def emit(kind, data):
    # The parent owns the anonymous pipe. No account/session object is serialized.
    print(json.dumps({"type": kind, "data": data}, ensure_ascii=True, separators=(",", ":")), flush=True)


class LoginView(ImageShow.Viewer):
    def show(self, image, **options):
        with io.BytesIO() as buf:
            image.save(buf, format="PNG")
            emit("qr", base64.b64encode(buf.getvalue()).decode("ascii"))
        return 1


def project(data):
    props = data.get("property_map") or {}

    def prop(item):
        item = item or {}
        info = item.get("info") or {}
        key = item.get("property_type", info.get("property_type"))
        return [key, info.get("name") or props.get(str(key), {}).get("name", ""), item.get("value")]

    rows = []
    for char in data.get("list", []):
        base = char.get("base") or char
        weapon = char.get("weapon") or base.get("weapon") or {}
        row = {key: base.get(key) for key in (
            "id", "name", "element", "level", "actived_constellation_num", "promote_level"
        )}
        if row["actived_constellation_num"] is None:
            row["actived_constellation_num"] = sum(bool(x.get("is_actived")) for x in char.get("constellations") or [])
        row["weapon"] = {key: weapon.get(key) for key in ("id", "name", "level", "affix_level", "promote_level")}
        row["skills"] = [[skill.get("skill_id"), skill.get("level")] for skill in char.get("skills") or []]
        row["relics"] = []
        for artifact in char.get("relics") or []:
            gear_set = artifact.get("set") or {}
            row["relics"].append({
                "position": artifact.get("pos_name"), "pos": artifact.get("pos"),
                "set": gear_set.get("id"), "setName": gear_set.get("name"),
                "main": prop(artifact.get("main_property")),
                "subs": [prop(item) for item in artifact.get("sub_property_list") or []],
            })
        rows.append(row)
    return rows


class VerificationProblem(Exception):
    """Only messages safe for the desktop view."""


def service_error(error):
    """Display a short server reason, excluding identifiers and URLs."""
    code = f"（{error.retcode}）" if isinstance(error.retcode, int) and error.retcode else ""
    message = getattr(error, "original", "")
    if isinstance(message, str) and re.fullmatch(r"[\u3400-\u9fff，。！、：；（）\s]{2,65}", message):
        return code + "  " + " ".join(message.split())
    return code or "，服务器未返回可用的确认信息"


@contextmanager
def verification_context(manager, url):
    """Bind a manual challenge to the exact record request in this session."""
    from yarl import URL
    request_url = URL(url)
    headers = {"x-rpc-challenge_game": "2", "x-rpc-page": "/ys",
               "x-rpc-challenge_path": request_url.path.removeprefix("/game_record")}
    trace = aiohttp.TraceConfig()

    async def received(_, __, params):
        if params.response.url.with_query(None) != request_url.with_query(None):
            return
        identity = params.response.headers.get("x-trace-id", "")
        if re.fullmatch(r"[a-zA-Z0-9._:-]{1,128}", identity):
            headers["x-rpc-challenge_trace"] = identity

    trace.on_request_end.append(received)
    factory = manager.create_session

    def session(**kwargs):
        kwargs["trace_configs"] = [*kwargs.get("trace_configs", ()), trace]
        return factory(**kwargs)

    # Scope the observer to one SDK client and one call, never the global
    # aiohttp session. No body, login or cookie headers are inspected.
    manager.create_session = session
    try:
        yield headers
    finally:
        manager.create_session = factory


def is_uid(value):
    return re.fullmatch(r"[0-9]{9,10}", value) is not None


async def selected_uid():
    """Read one short line from the desktop. A closed pipe cancels the request."""
    loop = asyncio.get_running_loop()
    choice = loop.create_future()

    def complete(value):
        if not choice.done():
            choice.set_result(value)

    def read():
        value = b""
        try:
            while len(value) < 12 and not value.endswith(b"\n"):
                part = os.read(0, 12 - len(value))
                if not part:
                    break
                value += part
        except OSError:
            value = b""
        try:
            loop.call_soon_threadsafe(complete, value)
        except RuntimeError:
            pass  # The desktop ended the session.

    # Blocking reads of anonymous pipes on Windows cannot be cancelled by
    # asyncio. A daemon reader must not keep the SDK session alive on timeout.
    threading.Thread(target=read, daemon=True).start()
    try:
        raw = await asyncio.wait_for(choice, timeout=120)
    except TimeoutError:
        raise VerificationProblem("选择账号已超时。请重新扫码。") from None
    if not re.fullmatch(rb"[0-9]{9,10}\r?\n", raw):
        return ""
    return raw.rstrip(b"\r\n").decode("ascii")


async def human_check(task):
    # Bind only to loopback and a per-attempt random URL. Never give the page
    # account cookies, account id, UID, or the ability to issue account queries.
    from aiohttp import web
    import secrets
    from pathlib import Path
    from genshin.models.auth.geetest import MMTResult
    page = Path(__file__).with_name('verify.html').read_bytes()
    future = asyncio.get_running_loop().create_future()
    path = "/" + secrets.token_urlsafe(24) + "/"
    app = web.Application(client_max_size=8192)
    headers = {"Cache-Control": "no-store", "Referrer-Policy": "no-referrer",
               "X-Frame-Options": "DENY", "X-Content-Type-Options": "nosniff"}

    async def respond(request):
        if request.host != host or future.done():
            raise web.HTTPForbidden()
        if request.path == path:
            return web.Response(body=page, content_type="text/html", headers=headers)
        if request.path == path + "challenge":
            return web.json_response({k: task[k] for k in ("gt", "challenge", "new_captcha")}, headers=headers)
        if request.headers.get("Origin") != origin or request.content_type != "application/json":
            raise web.HTTPForbidden()
        try:
            answer = MMTResult.model_validate(await request.json()).model_dump()
            if not all(isinstance(s, str) and 0 < len(s) <= 2048 for s in answer.values()):
                raise ValueError()
            if not answer["geetest_challenge"].startswith(task["challenge"]):
                raise ValueError()
        except (ValueError, TypeError):
            raise web.HTTPBadRequest() from None
        if future.done():
            raise web.HTTPConflict()
        future.set_result(answer)
        return web.Response(status=204, headers=headers)

    app.router.add_get(path, respond)
    app.router.add_get(path + "challenge", respond)
    app.router.add_post(path + "answer", respond)
    runner = web.AppRunner(app, access_log=None)
    await runner.setup()
    try:
        site = web.TCPSite(runner, "127.0.0.1", 0)
        await site.start()
        host = "127.0.0.1:" + str(runner.addresses[0][1])
        origin = "http://" + host
        url = origin + path
        emit("verification", url)
        try:
            return await asyncio.wait_for(future, timeout=130)
        except TimeoutError:
            raise VerificationProblem("电脑端验证已超时。请关闭旧验证页，重新扫码。") from None
    finally:
        await runner.cleanup()


class RecordClient(genshin.Client):
    """A single human-approved retry of the same CN record request."""
    proof = None
    prompted = False
    scanned = False
    stage = "生成二维码"

    async def _check_qrcode(self, ticket):
        # The SDK owns polling and authentication. Publish only the UI state.
        from genshin.models.auth.qrcode import QRCodeStatus
        self.stage = "扫码确认"
        result = await super()._check_qrcode(ticket)
        if result[0] is QRCodeStatus.SCANNED and not self.scanned:
            self.scanned = True
            emit("scanned", None)
        return result

    async def request_hoyolab(self, url, **kwargs):
        from genshin.client import routes
        record = str(routes.RECORD_URL.get_url(self.region, self.default_game))
        if str(url) not in {record + "/character/list", record + "/character/detail"}:
            return await super().request_hoyolab(url, **kwargs)
        self.stage = "角色列表" if str(url).endswith("/list") else "装备详情"
        emit("status", f"正在读取{self.stage}…")
        kwargs["headers"] = dict(kwargs.get("headers") or {})
        if self.proof:
            kwargs["headers"]["x-rpc-challenge"] = self.proof
        try:
            with verification_context(self.cookie_manager, url) as headers:
                return await super().request_hoyolab(url, **kwargs)
        except genshin.errors.GeetestError as err:
            if self.prompted:
                raise VerificationProblem(f"战绩接口仍要求验证（{err.retcode}）。本次已停止，请稍后重试或查公开展柜。") from None
            self.prompted = True
            emit("status", f"{self.stage}要求电脑端人机验证（{err.retcode}），正在准备验证页…")
        base = routes.CARD_WAPI_URL.get_url(self.region)
        operation = "获取验证任务"
        try:
            try:
                task = await super().request_hoyolab(base / "createVerification", params={"is_high": "true"}, headers=headers)
            except genshin.errors.DailyGeetestTriggered as challenge:
                # genshin.py checks responses for a captcha *before* returning
                # data. A successful createVerification response looks like
                # a challenge too. It must still be solved by the user.
                if challenge.retcode != 0:
                    raise
                task = {"gt": challenge.gt, "challenge": challenge.challenge}
            if not isinstance(task, dict) or not all(isinstance(task.get(k), str) and task[k] for k in ("challenge", "gt")):
                raise VerificationProblem(f"{self.stage} · 米游社未返回可用的网页验证任务。可稍后重试或使用公开展柜。")
            task.setdefault("new_captcha", 1)
            answer = await human_check(task)
            operation = "提交验证结果"
            emit("status", "正在向米游社确认验证结果…")
            confirmed = await super().request_hoyolab(base / "verifyVerification", method="POST", data=answer, headers=headers)
            if not isinstance(confirmed, dict) or not isinstance(confirmed.get("challenge"), str) or not confirmed["challenge"]:
                raise VerificationProblem(f"{self.stage} · 米游社未确认此次验证。请稍后再试或改用公开展柜。")
            self.proof = confirmed["challenge"]
        except genshin.errors.GenshinException as err:
            if operation == "提交验证结果" and err.retcode == 10306:
                raise VerificationProblem(
                    f"{self.stage} · 扫码登录已确认，米游社未接受本次战绩验证（10306）。"
                    "本次读取已停止，无需等待手机推送。"
                ) from None
            raise VerificationProblem(f"{self.stage} · {operation}失败{service_error(err)}。请稍后重试或使用公开展柜。") from None
        emit("status", "电脑端验证已通过，正在继续同步练度…")
        kwargs["headers"]["x-rpc-challenge"] = self.proof
        try:
            return await super().request_hoyolab(url, **kwargs)
        except genshin.errors.GeetestError as err:
            raise VerificationProblem(f"战绩接口仍要求验证（{err.retcode}），已停止本次读取。请稍后重试或使用公开展柜。") from None


async def read_account(client):
    client.stage = "生成二维码"
    await asyncio.wait_for(client.login_with_qrcode(), timeout=145)
    client.stage = "绑定账号"
    emit("status", "已确认登录，正在读取绑定的国服原神账号…")
    choices = {}
    for account in await asyncio.wait_for(client.get_game_accounts(), timeout=25):
        uid = str(account.uid)
        if account.game != genshin.Game.GENSHIN or not is_uid(uid):
            continue
        if genshin.utility.recognize_region(account.uid, game=account.game) != genshin.Region.CHINESE:
            continue
        choices[uid] = account
    if not choices:
        raise VerificationProblem("此米游社账号没有可用的国服原神角色。请检查米游社的角色绑定。")
    emit("roles", [{"uid": uid, "server": str(a.server_name)[:32]} for uid, a in choices.items()])
    uid = await selected_uid()
    if uid not in choices:
        raise VerificationProblem("没有选择本次登录下的账号，已停止读取。")
    client.stage = "角色列表"
    detail = await asyncio.wait_for(
        client.get_genshin_detailed_characters(choices[uid].uid, return_raw_data=True), timeout=200
    )
    client.stage = "角色数据解析"
    rows = project(detail)
    if not rows:
        raise VerificationProblem("米游社未返回角色详情。已有练度保留，可稍后再试。")
    emit("account", {"uid": uid, "rows": rows})


async def sync():
    # SDK's documented QR login calls PIL.show(). Use an in-process viewer so
    # the one-time code never goes through a temporary file or external viewer.
    ImageShow.register(LoginView, order=0)
    client = RecordClient(game=genshin.Game.GENSHIN, region=genshin.Region.CHINESE, lang="zh-cn")
    try:
        await read_account(client)
    except VerificationProblem:
        raise
    except TimeoutError:
        msg = "扫码超时，请刷新二维码。" if client.stage == "扫码确认" else "请求超时，请检查网络后重试。"
    except genshin.errors.DataNotPublic:
        msg = "战绩未开放或无查看权限。请检查战绩权限，也可使用公开展柜。"
    except genshin.errors.GeetestError as ex:
        msg = f"米游社要求额外验证（{ex.retcode}），此步骤未提供可用的验证页。无需等待手机推送。"
    except genshin.errors.InvalidCookies as ex:
        msg = f"本次登录已失效（{ex.retcode}），请重新扫码。"
    except genshin.errors.GenshinException as ex:
        msg = f"米游社未完成请求{service_error(ex)}。请稍后重试或使用公开展柜。"
    except (OSError, aiohttp.ClientError):
        msg = "连接米游社失败，请检查网络。"
    except Exception:
        msg = "返回格式无法识别。请保留此步骤名称以便排查。"
    else:
        return
    raise VerificationProblem(f"{client.stage} · {msg}") from None


async def showcase(uid):
    if not is_uid(uid):
        emit("error", "请输入 9 或 10 位游戏 UID。")
        return
    async with aiohttp.ClientSession(headers={"User-Agent": "RotationLab/1.0 (Windows; personal Genshin rotation planner)"}) as session:
        async with session.get(f"https://enka.network/api/uid/{uid}/", allow_redirects=False) as response:
            if response.status != 200:
                emit("error", {404: "未找到此 UID。", 429: "请求过于频繁，请稍后重试。", 424: "游戏服务暂时不可用。"}.get(response.status, f"展柜服务返回 {response.status}，请稍后再试。"))
                return
            data = await response.json()
            emit("showcase", {"uid": uid, "ttl": data.get("ttl", 60), "rows": data.get("avatarInfoList", [])})


async def main():
    try:
        if len(sys.argv) == 2 and sys.argv[1] == "mys":
            await asyncio.wait_for(sync(), timeout=510)
        elif len(sys.argv) == 2:
            await asyncio.wait_for(showcase(sys.argv[1]), timeout=18)
    except TimeoutError:
        emit("error", "登录或请求超时，请重新开始。")
    except VerificationProblem as ex:
        emit("error", str(ex))
    except genshin.errors.GeetestError as ex:
        emit("error", f"登录或绑定账号环节要求额外验证（{ex.retcode}）。本次没有可用的网页验证，手机未必收到推送。请稍后重试或使用公开展柜。")
    except genshin.errors.DataNotPublic:
        emit("error", "战绩未开放或当前账号无权读取。请检查米游社角色绑定与战绩权限。")
    except genshin.errors.GenshinException as ex:
        emit("error", f"米游社未完成请求（{ex.retcode}）。请在官方 App 确认账号状态后重试。")
    except (OSError, aiohttp.ClientError):
        emit("error", "无法连接数据源，请检查网络或稍后重试。")
    except Exception:
        emit("error", "数据格式与当前版本不兼容，或登录已失效。请重新同步或使用展柜。")


if __name__ == "__main__":
    asyncio.run(main())
