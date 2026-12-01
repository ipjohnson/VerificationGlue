"""Prints the state each test of an MTP test host reports, as Visual Studio and C# Dev Kit receive it.

Usage: python3 -I result_states.py <test host executable>

It starts the host in server mode, discovers and runs every test, and prints each result's
execution-state ("failed" or "error") and the first line of its error message.
"""
import json
import socket
import subprocess
import sys
import uuid


def send(conn, message):
    body = json.dumps(message).encode()
    conn.sendall(b"Content-Length: %d\r\n\r\n" % len(body) + body)


def receive(conn, buffer):
    while b"\r\n\r\n" not in buffer:
        chunk = conn.recv(65536)
        if not chunk:
            raise EOFError("host closed the connection")
        buffer += chunk
    header, rest = buffer.split(b"\r\n\r\n", 1)
    length = next(int(line.split(b":")[1]) for line in header.split(b"\r\n") if line.lower().startswith(b"content-length"))
    while len(rest) < length:
        rest += conn.recv(65536)
    return json.loads(rest[:length]), rest[length:]


def call(conn, buffer, request_id, method, params, nodes):
    send(conn, {"jsonrpc": "2.0", "id": request_id, "method": method, "params": params})
    done = False
    pending = method.startswith("testing/")
    while not done or pending:
        message, buffer = receive(conn, buffer)
        if message.get("id") == request_id and "method" not in message:
            if "error" in message:
                raise RuntimeError(message["error"])
            done = True
        elif message.get("method") == "testing/testUpdates/tests":
            changes = message["params"].get("changes")
            if changes is None:
                pending = False
            else:
                nodes.extend(change["node"] for change in changes)
        elif "id" in message and "method" in message:
            send(conn, {"jsonrpc": "2.0", "id": message["id"], "result": None})
    return buffer


def main():
    host = sys.argv[1]
    listener = socket.socket()
    listener.bind(("127.0.0.1", 0))
    listener.listen(1)
    port = listener.getsockname()[1]
    process = subprocess.Popen([host, "--server", "--client-host", "127.0.0.1", "--client-port", str(port)],
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    conn, _ = listener.accept()
    conn.settimeout(60)
    buffer = b""
    buffer = call(conn, buffer, 1, "initialize", {
        "processId": 0,
        "clientInfo": {"name": "result_states", "version": "1.0"},
        "capabilities": {"testing": {"debuggerProvider": False}},
    }, [])
    discovered = []
    buffer = call(conn, buffer, 2, "testing/discoverTests", {"runId": str(uuid.uuid4())}, discovered)
    tests = [{"uid": node["uid"], "display-name": node["display-name"]} for node in discovered]
    results = []
    buffer = call(conn, buffer, 3, "testing/runTests", {"runId": str(uuid.uuid4()), "tests": tests}, results)
    for node in sorted(results, key=lambda node: node["display-name"]):
        if node.get("execution-state") in ("discovered", "in-progress"):
            continue
        message = node.get("error.message", "").splitlines()
        print(node["display-name"], node["execution-state"], message[0] if message else "", sep="  ")
    send(conn, {"jsonrpc": "2.0", "method": "exit", "params": {}})
    conn.close()
    process.wait(timeout=30)


main()
