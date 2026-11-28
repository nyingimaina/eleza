use serde_json::Value;
use std::io::Write;
use std::process::{Command, Stdio};

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let text = std::env::args().skip(1).collect::<Vec<_>>().join(" ");
    let text = if text.trim().is_empty() {
        "Hello from telegram-notify (Rust)".to_string()
    } else {
        text
    };

    let result = send(&text)?;
    println!("sent: {result}");
    Ok(())
}

/// Spawn the CLI, hand it the text on stdin, and read the one JSON object it prints.
fn send(text: &str) -> Result<Value, Box<dyn std::error::Error>> {
    let binary = std::env::var("TELEGRAM_NOTIFY_BIN").unwrap_or_else(|_| "telegram-notify".to_string());

    let mut child = Command::new(binary)
        .args(["send", "--json", "--stdin"])
        .stdin(Stdio::piped())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        .spawn()?;

    // Write the message, then close stdin: the CLI reads until EOF.
    child
        .stdin
        .take()
        .expect("stdin is piped")
        .write_all(text.as_bytes())?;

    let output = child.wait_with_output()?;
    let result: Value = serde_json::from_slice(&output.stdout).unwrap_or_else(|_| {
        serde_json::json!({
            "ok": false,
            "error": { "kind": "Other", "message": String::from_utf8_lossy(&output.stdout) }
        })
    });

    if !output.status.success() {
        return Err(format!(
            "telegram-notify failed ({}): {} / {}",
            output.status,
            result,
            String::from_utf8_lossy(&output.stderr)
        )
        .into());
    }

    Ok(result)
}
