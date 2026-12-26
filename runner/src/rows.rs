//! The written comparison rule for SQL questions (ADR 0020): the rows count and the names of the
//! columns do not. The order of the rows counts only when the question says so.

use std::collections::HashMap;

use serde_json::Number;

use crate::contract::SqlValue;

/// Two numbers with a smaller difference are the same. SQL calculates with fractions that a
/// computer cannot store exactly, and an author writes six decimals at most.
const TOLERANCE: f64 = 1e-6;
/// Rows that are compared with each other one by one. Nearly all rows find their partner before.
const MAX_UNMATCHED: usize = 1000;

/// One row of a result.
type Row = Vec<SqlValue>;

/// True when the output of the sandbox holds the expected rows. Its first line names the columns.
pub fn same_rows(output: &[u8], expected: &[Row], order_matters: bool) -> bool {
    let Some(actual) = rows_of(output) else {
        return false;
    };
    if actual.len() != expected.len() {
        return false;
    }
    if order_matters {
        actual.iter().zip(expected).all(|(row, other)| same_row(row, other))
    } else {
        same_in_any_order(&actual, expected)
    }
}

/// Reads one JSON array per line. None when the output is something else.
fn rows_of(output: &[u8]) -> Option<Vec<Row>> {
    let mut lines = std::str::from_utf8(output).ok()?.lines();
    let _names: Vec<String> = serde_json::from_str(lines.next()?).ok()?;
    lines.map(|line| serde_json::from_str(line).ok()).collect()
}

/// Every row needs a partner of its own, so a row that is there twice has to be expected twice.
fn same_in_any_order(actual: &[Row], expected: &[Row]) -> bool {
    let mut waiting: HashMap<String, Vec<&Row>> = HashMap::new();
    for row in expected {
        waiting.entry(rounded(row)).or_default().push(row);
    }
    let alone: Vec<&Row> =
        actual.iter().filter(|row| waiting.get_mut(&rounded(row)).and_then(Vec::pop).is_none()).collect();
    // Two numbers that are nearly the same can still be rounded to different ones.
    let mut left: Vec<&Row> = waiting.into_values().flatten().collect();
    alone.len() <= MAX_UNMATCHED
        && alone.iter().all(|row| {
            let partner = left.iter().position(|other| same_row(row, other));
            partner.map(|index| left.swap_remove(index)).is_some()
        })
}

/// A row as a text that is the same for nearly all equal rows.
fn rounded(row: &Row) -> String {
    let cells: Vec<String> = row
        .iter()
        .map(|cell| match cell {
            SqlValue::Null => "null".to_string(),
            SqlValue::Text(text) => format!("{text:?}"),
            SqlValue::Number(number) => match whole(number) {
                Some(number) => number.to_string(),
                None => format!("{:.6}", number.as_f64().unwrap_or(f64::NAN)),
            },
        })
        .collect();
    cells.join(",")
}

/// The same number of cells, and each of them equal.
fn same_row(row: &Row, other: &Row) -> bool {
    row.len() == other.len() && row.iter().zip(other).all(|(cell, other)| same_cell(cell, other))
}

/// The text "3" is not the number 3, and NULL equals only NULL.
fn same_cell(cell: &SqlValue, other: &SqlValue) -> bool {
    match (cell, other) {
        (SqlValue::Null, SqlValue::Null) => true,
        (SqlValue::Text(text), SqlValue::Text(other)) => text == other,
        (SqlValue::Number(number), SqlValue::Number(other)) => same_number(number, other),
        _ => false,
    }
}

fn same_number(number: &Number, other: &Number) -> bool {
    if let (Some(number), Some(other)) = (whole(number), whole(other)) {
        return number == other;
    }
    let (Some(number), Some(other)) = (number.as_f64(), other.as_f64()) else {
        return false;
    };
    // A sum of billions has fewer exact decimals than a sum of cents.
    (number - other).abs() <= TOLERANCE.max(number.abs() * 1e-12)
}

/// The number without a fraction, also when it is written as 3.0. Above that size, a number with
/// a fraction part cannot say exactly which whole number it is.
fn whole(number: &Number) -> Option<i64> {
    number.as_i64().or_else(|| {
        let value = number.as_f64()?;
        (value.fract() == 0.0 && value.abs() < 9e15).then_some(value as i64)
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Compares two results that are written as JSON.
    fn same(output: &str, expected: &str, order_matters: bool) -> bool {
        let expected: Vec<Row> = serde_json::from_str(expected).unwrap();
        same_rows(output.as_bytes(), &expected, order_matters)
    }

    #[test]
    fn the_order_counts_only_when_the_question_says_so() {
        let output = "[\"name\"]\n[\"Ada\"]\n[\"Bob\"]\n";
        assert!(same(output, r#"[["Ada"],["Bob"]]"#, true));
        assert!(!same(output, r#"[["Bob"],["Ada"]]"#, true));
        assert!(same(output, r#"[["Bob"],["Ada"]]"#, false));
    }

    /// A missing DISTINCT or a wrong join often shows only in the number of equal rows.
    #[test]
    fn a_row_that_is_there_twice_counts_twice() {
        let output = "[\"n\"]\n[1]\n[1]\n[2]\n";
        assert!(same(output, "[[2],[1],[1]]", false));
        assert!(!same(output, "[[2],[2],[1]]", false));
        assert!(!same(output, "[[1],[2]]", false));
        assert!(!same("[\"n\",\"m\"]\n[1,2]\n", "[[1]]", false));
    }

    /// 0.1 + 0.2 is not exactly 0.3 in any database.
    #[test]
    fn small_differences_of_fractions_do_not_matter() {
        assert!(same("[\"n\"]\n[0.30000000000000004]\n", "[[0.3]]", true));
        assert!(same("[\"n\"]\n[0.6666666666666666]\n", "[[0.666667]]", false));
        assert!(same("[\"n\"]\n[7.0]\n", "[[7]]", false));
        // Rounded to six decimals, these two are different.
        assert!(same("[\"n\"]\n[1.00000049999]\n", "[[1.0000005]]", false));
        assert!(!same("[\"n\"]\n[0.67]\n", "[[0.666667]]", false));
        assert!(!same("[\"n\"]\n[1000000.5]\n", "[[1000000.51]]", true));
    }

    /// Large ids must not become equal because a fraction cannot hold them.
    #[test]
    fn whole_numbers_are_compared_exactly() {
        assert!(same("[\"id\"]\n[9007199254740993]\n", "[[9007199254740993]]", false));
        assert!(!same("[\"id\"]\n[9007199254740993]\n", "[[9007199254740992]]", false));
    }

    #[test]
    fn texts_numbers_and_null_are_different_things() {
        assert!(same("[\"x\"]\n[null]\n", "[[null]]", false));
        assert!(!same("[\"x\"]\n[\"3\"]\n", "[[3]]", false));
        assert!(!same("[\"x\"]\n[null]\n", "[[\"null\"]]", false));
        assert!(!same("[\"x\"]\n[\"ada\"]\n", "[[\"Ada\"]]", false));
        // The separator of two cells can also stand inside a text.
        assert!(!same("[\"x\",\"y\"]\n[\"a\\\",\\\"b\",1]\n", "[[\"a\",1]]", false));
    }

    #[test]
    fn a_result_can_be_empty() {
        assert!(same("[\"name\"]\n", "[]", true));
        assert!(!same("[\"name\"]\n", "[[1]]", true));
        assert!(!same("", "[]", true));
        assert!(!same("hello\n", "[]", true));
    }
}
