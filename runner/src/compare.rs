//! The written comparison rule for stdio questions:
//! trailing whitespace on each line, CRLF versus LF, and blank lines at the end do not matter.
//! Everything else does, including leading spaces and blank lines in the middle.

/// True when the program's output counts as the expected answer.
pub fn same_output(actual: &[u8], expected: &str) -> bool {
    // Output that is not valid UTF-8 cannot match an expected text.
    let Ok(actual) = std::str::from_utf8(actual) else {
        return false;
    };
    lines(actual) == lines(expected)
}

/// Splits a text into lines, without the whitespace that the rule ignores.
fn lines(text: &str) -> Vec<&str> {
    let mut lines: Vec<&str> = text.split('\n').map(str::trim_end).collect();
    while lines.last().is_some_and(|line| line.is_empty()) {
        lines.pop();
    }
    lines
}

#[cfg(test)]
mod tests {
    use super::same_output;

    /// Differences that nobody can see must not cost a point.
    #[test]
    fn ignores_trailing_whitespace_and_line_endings() {
        assert!(same_output(b"6", "6\n"));
        assert!(same_output(b"1 2  \r\n3\r\n\r\n", "1 2\n3\n"));
        assert!(same_output(b"", "\n"));
    }

    /// Everything visible stays strict, including spaces inside a line.
    #[test]
    fn keeps_every_other_difference() {
        assert!(!same_output(b"7\n", "6\n"));
        assert!(!same_output(b" 6\n", "6\n"));
        assert!(!same_output(b"1\n\n2\n", "1\n2\n"));
        assert!(!same_output(b"1 2\n", "12\n"));
        assert!(!same_output(b"\xff", "6\n"));
    }
}
