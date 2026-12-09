import asyncio
from contextlib import suppress


class WsHub:
    def __init__(self, capacity=64, max_clients=32):
        self.slots = asyncio.Semaphore(max_clients)
        self.capacity = capacity
        self.clients = {}

    def broadcast(self, event):
        # No network I/O on the ingest path. Overflow terminates that sender only.
        for queue, task in list(self.clients.items()):
            try:
                queue.put_nowait(event)
            except asyncio.QueueFull:
                task.cancel()

    async def serve(self, ws):
        if self.slots.locked():
            await ws.close(code=1013)  # Reject handshake without creating sender/receiver tasks.
            return
        async with self.slots:
            await self._serve(ws)

    async def _serve(self, ws):
        await ws.accept()
        queue = asyncio.Queue(self.capacity)

        async def send():
            while True:
                try:
                    event = await asyncio.wait_for(queue.get(), 20)
                except TimeoutError:
                    event = {"type": "ping"}
                await asyncio.wait_for(ws.send_json(event), 5)

        async def receive():
            while True:
                message = await ws.receive()
                if message["type"] == "websocket.disconnect":
                    return

        sender = asyncio.create_task(send())
        receiver = asyncio.create_task(receive())
        self.clients[queue] = sender
        try:
            await asyncio.wait([sender, receiver], return_when=asyncio.FIRST_COMPLETED)
        finally:
            self.clients.pop(queue, None)
            for task in (sender, receiver):
                task.cancel()
                with suppress(asyncio.CancelledError, Exception):
                    await task
            with suppress(Exception):
                await asyncio.wait_for(ws.close(code=1013), 1)

    async def close(self):
        tasks = list(self.clients.values())
        for task in tasks:
            task.cancel()
        await asyncio.gather(*tasks, return_exceptions=True)
