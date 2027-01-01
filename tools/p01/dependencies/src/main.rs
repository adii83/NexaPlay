//! Inert child for the private, inherited-pipe test. Never accepts file paths.
use std::io::{self, Read};

fn main() {
    let mut bytes = Vec::new();
    if io::stdin().take(65).read_to_end(&mut bytes).is_err() || bytes != b"1:PING" {
        std::process::exit(2);
    }
    println!("1:PONG:{}", std::process::id());
}
