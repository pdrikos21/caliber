//! The other side of probe/probe.c: that program itself, and how to read the line that it writes.

use std::time::Duration;

/// The compiled program. build.rs makes it.
pub const PROGRAM: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/probe"));
/// Its name in the folder of the source. The contract allows no source file with a dot in front.
pub const FILE_NAME: &str = ".probe";
/// No line is longer than this.
pub const MAX_LINE_BYTES: usize = 160;
/// Every line begins with this control character.
const MARK: u8 = 0x1e;

/// What one program used, together with everything that it started.
#[derive(Debug, PartialEq, Eq)]
pub struct Measurement {
    /// Why the program could not even start, as the number of the system. 0 when it did.
    pub start_error: i32,
    /// Real time from its start to its end.
    pub wall: Duration,
    /// Time of the processor. Threads that work side by side add up.
    pub cpu: Duration,
    /// The most memory that its largest process held at once, in KB.
    pub peak_memory_kb: u64,
    /// How often the kernel stopped something at the memory limit.
    pub memory_kills: u64,
}

/// Cuts the line off the end of the error output. A program can print such lines as well, but
/// never the last one. None means that the probe did not come to its end.
pub fn take_line(stderr: &mut Vec<u8>) -> Option<Measurement> {
    let start = stderr.iter().rposition(|byte| *byte == MARK)?;
    let measurement = read(std::str::from_utf8(&stderr[start + 1..]).ok()?.strip_suffix('\n')?)?;
    stderr.truncate(start);
    Some(measurement)
}

/// Reads the five numbers. More or fewer of them are not from the probe.
fn read(line: &str) -> Option<Measurement> {
    let mut numbers = line.split(' ').map(|word| word.parse::<u64>().ok());
    let mut next = || numbers.next().flatten();
    let measurement = Measurement {
        start_error: next()?.try_into().ok()?,
        wall: Duration::from_micros(next()?),
        cpu: Duration::from_micros(next()?),
        peak_memory_kb: next()?,
        memory_kills: next()?,
    };
    numbers.next().is_none().then_some(measurement)
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A program that prints a line of its own must not choose its own memory.
    #[test]
    fn only_the_last_line_counts_and_the_rest_stays() {
        let mut stderr = b"warning\x1e0 1 1 1 0\n\x1e0 526078 25146 10608 0\n".to_vec();
        let measurement = take_line(&mut stderr).unwrap();
        assert_eq!(measurement.wall, Duration::from_micros(526_078));
        assert_eq!(measurement.cpu, Duration::from_micros(25_146));
        assert_eq!((measurement.peak_memory_kb, measurement.memory_kills), (10_608, 0));
        assert_eq!(stderr, b"warning\x1e0 1 1 1 0\n");
    }

    /// The error output of a program that was stopped has no line, or only a part of one.
    #[test]
    fn without_a_whole_line_nothing_is_measured_and_nothing_is_lost() {
        for text in
            ["", "Traceback\n", "\x1e0 1 2 3", "\x1e0 1 2 3\n", "\x1e0 1 2 3 4 5\n", "\x1e0 1 2 -3 4\n"]
        {
            let mut stderr = text.as_bytes().to_vec();
            assert_eq!(take_line(&mut stderr), None, "{text:?}");
            assert_eq!(stderr, text.as_bytes());
        }
    }
}
