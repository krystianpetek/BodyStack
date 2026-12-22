"""A made-up Fitatu that accepts anybody and has the same breakfast every day."""
import base64
import http.server
import json


def token(user):
    part = lambda value: base64.urlsafe_b64encode(json.dumps(value).encode()).decode().rstrip("=")
    return f"{part({'alg': 'none'})}.{part({'id': user})}.signature"


class Fitatu(http.server.BaseHTTPRequestHandler):
    def answer(self, status, content):
        body = json.dumps(content).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        self.answer(200, {"token": token("owner"), "refresh_token": "made-up"})

    def do_GET(self):
        if self.headers.get("Authorization") != f"Bearer {token('owner')}":
            self.answer(401, {})
            return
        porridge = {"name": "Porridge", "energy": 500}
        self.answer(200, {"dietPlan": {"breakfast": {"mealName": "Breakfast", "items": [porridge]}}})

    def log_message(self, *args):
        pass


http.server.ThreadingHTTPServer(("0.0.0.0", 9000), Fitatu).serve_forever()
