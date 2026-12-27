import json
import random
import time
from typing import Dict, Optional

import gradio as gr
from fastapi import FastAPI, WebSocket, WebSocketDisconnect
from gradio.routes import App as GradioApp

try:
    import spaces
except ImportError:
    spaces = None


class Room:
    def __init__(
        self,
        code: str,
        host_ws: WebSocket,
        device_name: str,
        os_version: str,
        screen_width: int,
        screen_height: int,
    ):
        self.code = code
        self.host_ws: WebSocket = host_ws
        self.controller_ws: Optional[WebSocket] = None
        self.device_name = device_name
        self.os_version = os_version
        self.screen_width = screen_width
        self.screen_height = screen_height
        self.connected_at = int(time.time() * 1000)
        self.helper_name: Optional[str] = None


rooms: Dict[str, Room] = {}


def generate_code() -> str:
    for _ in range(1000):
        code = str(random.randint(100000, 999999))
        if code not in rooms:
            return code
    return str(int(time.time() * 1000))[-6:]


async def safe_send_json(ws: Optional[WebSocket], payload: dict) -> None:
    if ws is None:
        return
    try:
        await ws.send_text(json.dumps(payload))
    except Exception:
        pass


def register_relay_routes(fastapi_app: FastAPI) -> None:
    @fastapi_app.get("/api/health")
    async def health():
        return {"status": "ok", "activeRooms": len(rooms), "publicRelay": True}

    @fastapi_app.get("/api/info")
    async def info():
        return {
            "appName": "MalasBangun",
            "port": 7860,
            "publicRelay": True,
            "lanAddresses": [],
            "clientAvailable": False,
            "clientSizeBytes": 0,
            "activeRooms": len(rooms),
        }

    @fastapi_app.websocket("/ws")
    async def websocket_relay(ws: WebSocket):
        await ws.accept()
        role: Optional[str] = None
        room_code: Optional[str] = None

        try:
            while True:
                event = await ws.receive()
                if event.get("type") == "websocket.disconnect":
                    break

                # Fast path: binary JPEG screen frame from host -> controller
                raw_bytes = event.get("bytes")
                if raw_bytes is not None:
                    if role == "host" and room_code and room_code in rooms:
                        room = rooms[room_code]
                        if room.controller_ws is not None:
                            try:
                                await room.controller_ws.send_bytes(raw_bytes)
                            except Exception:
                                pass
                    continue

                raw_text = event.get("text")
                if not raw_text:
                    continue

                try:
                    msg = json.loads(raw_text)
                except Exception:
                    continue

                if not isinstance(msg, dict):
                    continue

                msg_type = msg.get("type", "")

                if msg_type == "subscribe_lobby":
                    role = "lobby"
                    await safe_send_json(
                        ws,
                        {"type": "lobby_ready", "publicRelay": True, "hosts": []},
                    )

                elif msg_type == "register_host":
                    if room_code and room_code in rooms and rooms[room_code].host_ws is ws:
                        old_room = rooms.pop(room_code)
                        if old_room.controller_ws is not None:
                            await safe_send_json(
                                old_room.controller_ws,
                                {
                                    "type": "session_ended",
                                    "reason": "Perangkat yang dibantu memulai ulang sesi.",
                                },
                            )

                    code = generate_code()
                    room = Room(
                        code=code,
                        host_ws=ws,
                        device_name=str(msg.get("deviceName", "Laptop"))[:64],
                        os_version=str(msg.get("osVersion", "Windows"))[:64],
                        screen_width=int(msg.get("screenWidth") or 1366),
                        screen_height=int(msg.get("screenHeight") or 768),
                    )
                    role = "host"
                    room_code = code
                    rooms[code] = room
                    await safe_send_json(
                        ws, {"type": "registered", "code": code, "publicRelay": True}
                    )

                elif msg_type == "join_room":
                    clean_code = "".join(ch for ch in str(msg.get("code", "")) if ch.isdigit())
                    helper_name = str(msg.get("helperName", "Pembantu")).strip()[:40] or "Pembantu"

                    if len(clean_code) != 6:
                        await safe_send_json(
                            ws,
                            {
                                "type": "error",
                                "code": "INVALID_CODE",
                                "message": "Kode bantuan harus terdiri dari 6 angka.",
                            },
                        )
                        continue

                    room = rooms.get(clean_code)
                    if room is None:
                        await safe_send_json(
                            ws,
                            {
                                "type": "error",
                                "code": "ROOM_NOT_FOUND",
                                "message": f"Kode {clean_code[:3]} {clean_code[3:]} tidak ditemukan. Pastikan laptop tujuan sudah menekan Minta Tolong.",
                            },
                        )
                        continue

                    if room.controller_ws is not None and room.controller_ws is not ws:
                        await safe_send_json(
                            ws,
                            {
                                "type": "error",
                                "code": "ROOM_BUSY",
                                "message": f"Laptop ini sedang dibantu oleh {room.helper_name or 'orang lain'}.",
                            },
                        )
                        continue

                    if room_code and room_code != clean_code and room_code in rooms:
                        prev = rooms[room_code]
                        if prev.controller_ws is ws:
                            prev.controller_ws = None
                            prev.helper_name = None
                            await safe_send_json(prev.host_ws, {"type": "helper_left"})

                    role = "controller"
                    room_code = clean_code
                    room.controller_ws = ws
                    room.helper_name = helper_name

                    await safe_send_json(
                        ws,
                        {
                            "type": "session_started",
                            "code": room.code,
                            "deviceName": room.device_name,
                            "osVersion": room.os_version,
                            "screenWidth": room.screen_width,
                            "screenHeight": room.screen_height,
                        },
                    )
                    await safe_send_json(
                        room.host_ws,
                        {"type": "helper_joined", "helperName": helper_name},
                    )

                elif msg_type in ("mouse", "key", "combo", "pointer", "quality", "fs_list", "fs_pull"):
                    if role == "controller" and room_code and room_code in rooms:
                        await safe_send_json(rooms[room_code].host_ws, msg)

                elif msg_type == "fs_list_result":
                    if role == "host" and room_code and room_code in rooms:
                        await safe_send_json(rooms[room_code].controller_ws, msg)

                elif msg_type in ("file_start", "file_chunk", "file_end", "file_ack"):
                    if room_code and room_code in rooms:
                        room = rooms[room_code]
                        target = room.host_ws if role == "controller" else room.controller_ws
                        await safe_send_json(target, msg)

                elif msg_type == "ping":
                    if role == "controller" and room_code and room_code in rooms:
                        await safe_send_json(
                            rooms[room_code].host_ws, {"type": "ping", "t": msg.get("t")}
                        )
                    else:
                        await safe_send_json(ws, {"type": "pong", "t": msg.get("t")})

                elif msg_type == "pong":
                    if role == "host" and room_code and room_code in rooms:
                        await safe_send_json(
                            rooms[room_code].controller_ws, {"type": "pong", "t": msg.get("t")}
                        )

                elif msg_type == "end_session":
                    if room_code and room_code in rooms:
                        room = rooms[room_code]
                        if role == "controller" and room.controller_ws is ws:
                            room.controller_ws = None
                            room.helper_name = None
                            room_code = None
                            role = "lobby"
                            await safe_send_json(room.host_ws, {"type": "helper_left"})
                            await safe_send_json(
                                ws,
                                {"type": "session_ended", "reason": "Anda mengakhiri sesi bantuan."},
                            )
                        elif role == "host" and room.host_ws is ws:
                            rooms.pop(room_code, None)
                            room_code = None
                            if room.controller_ws is not None:
                                await safe_send_json(
                                    room.controller_ws,
                                    {
                                        "type": "session_ended",
                                        "reason": f"{room.device_name} menghentikan berbagi layar.",
                                    },
                                )

        except WebSocketDisconnect:
            pass
        except Exception:
            pass
        finally:
            if room_code and room_code in rooms:
                room = rooms[room_code]
                if role == "host" and room.host_ws is ws:
                    rooms.pop(room_code, None)
                    if room.controller_ws is not None:
                        await safe_send_json(
                            room.controller_ws,
                            {
                                "type": "session_ended",
                                "reason": f"Koneksi ke {room.device_name} terputus.",
                            },
                        )
                elif role == "controller" and room.controller_ws is ws:
                    room.controller_ws = None
                    room.helper_name = None
                    await safe_send_json(room.host_ws, {"type": "helper_left"})


# Attach our /ws and /api/health routes directly onto Gradio's native FastAPI app
_orig_create_app = GradioApp.create_app


@classmethod
def _create_app_with_relay(cls, *args, **kwargs):
    fastapi_app = _orig_create_app(*args, **kwargs)
    register_relay_routes(fastapi_app)
    return fastapi_app


GradioApp.create_app = _create_app_with_relay


def status_text() -> str:
    return f"MalasBangun Relay Server aktif. Ruang bantuan aktif saat ini: {len(rooms)}."


if spaces is not None:
    @spaces.GPU(duration=5)
    def check_status_action() -> str:
        return status_text()
else:
    def check_status_action() -> str:
        return status_text()


with gr.Blocks(title="MalasBangun Relay Server") as demo:
    gr.Markdown("# MalasBangun Relay Server")
    gr.Markdown(
        "Server penghubung jarak jauh (mode beda Wi-Fi / Internet) untuk aplikasi Windows **MalasBangun.exe**. "
        "Demi privasi, tidak ada daftar pengguna yang ditampilkan di sini; koneksi hanya memakai kode 6 angka."
    )
    out = gr.Textbox(label="Status Server", value=status_text, interactive=False)
    btn = gr.Button("Periksa Status")
    btn.click(fn=check_status_action, outputs=out)


if __name__ == "__main__":
    demo.launch(ssr_mode=False)
