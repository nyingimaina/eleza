# Integrating from another language

The CLI is the stable surface. The contract is small:

1. Spawn `telegram-notify send --json --stdin`.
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
| exit `4` | Telegram refused (fix token/chat/rights/message) |
| exit `5` | Telegram unreachable (retry later) |

Success:

```json
{"ok":true,"chatId":123,"parts":1,"messageIds":[42]}
```

Failure:

```json
{"ok":false,"error":{"kind":"Network","message":"Could not reach Telegram. Check the network connection and try again."}}
```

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
    let bin = std::env::var("TELEGRAM_NOTIFY_BIN").unwrap_or_else(|_| "telegram-notify".into());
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
            "telegram-notify failed ({}): {} / {}",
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
        ["telegram-notify", "send", "--json", "--stdin"],
        input=text.encode("utf-8"),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        timeout=60,
    )
    result = json.loads(proc.stdout or b"{}")
    if proc.returncode != 0:
        raise RuntimeError(f"telegram-notify failed ({proc.returncode}): {result} / {proc.stderr.decode()}")
    return result
```

## Go

```go
cmd := exec.Command("telegram-notify", "send", "--json", "--stdin")
cmd.Stdin = strings.NewReader(text)
var out, errBuf bytes.Buffer
cmd.Stdout = &out
cmd.Stderr = &errBuf
if err := cmd.Run(); err != nil {
    return fmt.Errorf("telegram-notify: %w: %s", err, errBuf.String())
}
var result map[string]any
if err := json.Unmarshal(out.Bytes(), &result); err != nil { return err }
```

## Node

```js
const { spawn } = require("node:child_process");

function send(text) {
  return new Promise((resolve, reject) => {
    const child = spawn("telegram-notify", ["send", "--json", "--stdin"]);
    let out = "", err = "";
    child.stdout.on("data", (d) => (out += d));
    child.stderr.on("data", (d) => (err += d));
    child.on("error", reject);
    child.on("close", (code) => {
      const result = JSON.parse(out || "{}");
      if (code !== 0) reject(new Error(`telegram-notify failed (${code}): ${JSON.stringify(result)} ${err}`));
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

- Run `telegram-notify check --json` first; it validates the token without sending.
- Run `telegram-notify send --dry-run --json` to check the arguments and the split count.
- In unit tests, replace the process with a fake that returns a fixed JSON object. Do not call Telegram.
