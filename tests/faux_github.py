"""Faux GitHub et serveur de fichiers, sur ce PC seulement : python faux_github.py port dossier [erreur]"""
import http.server, json, os, sys, urllib.parse as u
port, root, fail = int(sys.argv[1]), sys.argv[2], len(sys.argv) > 3; live = []; draft = {}
class H(http.server.BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'
    def log_message(self, *a): pass
    def out(self, code, data=b''):
        b = data if isinstance(data, bytes) else json.dumps(data).encode(); self.send_response(code); self.send_header('Content-Length', str(len(b))); self.end_headers()
        for i in range(0, len(b), 65536): self.wfile.write(b[i:i + 65536])
        self.wfile.flush()
    def body(self): return self.rfile.read(int(self.headers.get('Content-Length') or 0))
    def do_GET(self):
        p = u.urlparse(self.path).path
        if p == '/etat': return self.out(200, dict(live=live, draft=draft))
        if p == '/repos/essai/essai': return self.out(200, dict(private=False))
        if p.endswith('/releases/latest'): return self.out(200, dict(tag_name=live[-1]['tag'])) if live else self.out(404)
        f = os.path.join(root, os.path.basename(p))
        self.out(200, open(f, 'rb').read()) if os.path.isfile(f) else self.out(404)
    def do_POST(self):
        q = u.urlparse(self.path); b = self.body()
        if 'faux-jeton' not in self.headers.get('Authorization', ''): return self.out(401)
        if q.path.endswith('/assets'):
            if fail: return self.out(500)
            draft['files'].append([u.parse_qs(q.query)['name'][0], len(b)]); return self.out(201, {})
        d = json.loads(b); draft.update(tag=d['tag_name'], files=[], hidden=d['draft']); self.out(201, dict(id=7))
    def do_PATCH(self): self.body(); live.append(dict(draft)); draft.clear(); self.out(200, {})
    def do_DELETE(self): draft.clear(); self.out(204)
http.server.ThreadingHTTPServer(('127.0.0.1', port), H).serve_forever()
