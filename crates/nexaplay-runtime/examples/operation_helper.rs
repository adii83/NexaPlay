use nexaplay_profile::MigrationProfile;
use std::{io, time::Duration};
fn main() {
    let profile = MigrationProfile::new(&std::env::current_dir().unwrap()).unwrap();
    if nexaplay_runtime::operations::helper::serve(
        io::BufReader::new(io::stdin()),
        io::stdout(),
        &profile,
        Duration::from_secs(5),
    )
    .is_err()
    {
        std::process::exit(2);
    }
}
