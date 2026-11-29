# Integrating from another language

The CLI is the stable surface. The contract is small:

1. Spawn `eleza send --json --stdin`.
2. Write the message to stdin, then close stdin.
3. Read stdout as one JSON object; read stderr for people.
4. Check the exit code.

## The contract

| Channel | Contents |
|---|---|
| stdin | UTF-8 message text |
| stdout | one JSON object (`--json`) or human text |
| stderr | human error text |
| exit `0` | sent |
| exit `2` | bad usage (a bug in the caller) |
| exit `3` | missing token or chat id (configuration) |
| exit `4` | Telegram refused, or no answer before the timeout |
| exit `5` | Telegram unreachable (retry later) |

Success:

```json
{"ok":true,"chatId":123,"parts":1,"messageIds":[42]}
```

Failure:

```json
{"ok":false,"error":{"kind":"Network","message":"Could not reach Telegram. Check the network connection and try again."}}
```

## Before sending

Run `eleza setup` once on the machine, or set `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID`. After that, the CLI uses
the saved bot and no token is passed.

## Asking a question

```bash
eleza ask --json --text "Deploy now?" --option "Yes" --option "No"
```

It blocks until a button is pressed (or a typed message with `--free-text`), or until `--wait` expires (exit `4`).
Parse:

```json
{"ok":true,"answer":{"kind":"option","index":0,"label":"Yes"}}
{"ok":true,"answer":{"kind":"text","text":"after lunch"}}
```

A question is one process and one reader. Do not run a `serve` and an `ask` against the same bot at the same time;
they would compete for updates.

## Serving a status menu

```bash
eleza serve --button "Health=http://127.0.0.1:5300/api/health" --button "Projects=http://127.0.0.1:5300/api/projects"
```

It is long-running and is the only reader for that bot. Supervise it (systemd `Restart=on-failure`). Buttons fetch a
GET URL and show the result; keep them read-only and free of secrets.

## Process rules

- **Close stdin** after writing. The CLI reads until EOF.
- **Read stdout and stderr concurrently** (or use a helper that does). Waiting for exit before draining a pipe can
  deadlock when a pipe fills.
- **Set a timeout** and kill the process tree if it expires. A send is bounded by the CLI's own retries, but a
  hung DNS lookup can still exceed your patience.
- **Pass secrets by environment**, not argv. `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` are inherited by the child.
- **Do not log the token or the message** unless you have decided the message is safe to log.
- **Treat delivery as at-least-once.** A timeout followed by a retry can duplicate a message.

## Rust

```rust
use serde_json::Value;
use std::io::Write;
use std::process::{Command, Stdio};

fn send(text: &str) -> Result<Value, Box<dyn std::error::Error>> {
    let bin = std::env::var("ELEZA_BIN").unwrap_or_else(|_| "eleza".into());
    let mut child = Command::new(bin)
        .args(["send", "--json", "--stdin"])
        .stdin(Stdio::piped())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        .spawn()?;

    child.stdin.take().unwrap().write_all(text.as_bytes())?;
    let output = child.wait_with_output()?;
    let result: Value = serde_json::from_slice(&output.stdout)?;

    if !output.status.success() {
        return Err(format!(
            "eleza failed ({}): {} / {}",
            output.status,
            result,
            String::from_utf8_lossy(&output.stderr)
        ).into());
    }
    Ok(result)
}
```

Full example: [examples/rust](../examples/rust).

## Python

```python
import json, os, subprocess

def send(text: str) -> dict:
    proc = subprocess.run(
        ["eleza", "send", "--json", "--stdin"],
        input=text.encode("utf-8"),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        timeout=60,
    )
    result = json.loads(proc.stdout or b"{}")
    if proc.returncode != 0:
        raise RuntimeError(f"eleza failed ({proc.returncode}): {result} / {proc.stderr.decode()}")
    return result
```

## Go

```go
cmd := exec.Command("eleza", "send", "--json", "--stdin")
cmd.Stdin = strings.NewReader(text)
var out, errBuf bytes.Buffer
cmd.Stdout = &out
cmd.Stderr = &errBuf
if err := cmd.Run(); err != nil {
    return fmt.Errorf("eleza: %w: %s", err, errBuf.String())
}
var result map[string]any
if err := json.Unmarshal(out.Bytes(), &result); err != nil { return err }
```

## Node

```js
const { spawn } = require("node:child_process");

function send(text) {
  return new Promise((resolve, reject) => {
    const child = spawn("eleza", ["send", "--json", "--stdin"]);
    let out = "", err = "";
    child.stdout.on("data", (d) => (out += d));
    child.stderr.on("data", (d) => (err += d));
    child.on("error", reject);
    child.on("close", (code) => {
      const result = JSON.parse(out || "{}");
      if (code !== 0) reject(new Error(`eleza failed (${code}): ${JSON.stringify(result)} ${err}`));
      else resolve(result);
    });
    child.stdin.end(text);
  });
}
```

## One-shot or long-lived?

The CLI is one-shot: one process per message. That is simple and safe, and fine for alerts, deploys and daily
digests. For thousands of messages per minute, use the .NET library in a long-lived process, or keep a small sender
service that owns the token and the retry policy.

## Throughput and rate limits

Telegram limits bots to roughly 30 messages per second and 20 per minute to one group. The CLI retries `429` using
Telegram's wait, so a burst delays rather than fails. Do not add an aggressive retry loop on top.

## Testing your integration

- Run `eleza check --json` first; it validates the token without sending.
- Run `eleza send --dry-run --json` to check the arguments and the split count.
- In unit tests, replace the process with a fake that returns a fixed JSON object. Do not call Telegram.
