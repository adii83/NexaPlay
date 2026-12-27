use unicode_general_category::{GeneralCategory::*, get_general_category};
use unicode_normalization::UnicodeNormalization;

pub fn normalize(text: Option<&str>) -> String {
    let mut output = String::new();
    let mut space = false;
    for ch in text.unwrap_or_default().nfd() {
        if matches!(ch, '\'' | '‘' | '’' | '`' | '´') {
            continue;
        }
        match get_general_category(ch) {
            NonspacingMark | SpacingMark | EnclosingMark => continue,
            UppercaseLetter | LowercaseLetter | TitlecaseLetter | ModifierLetter | OtherLetter
            | DecimalNumber => {
                if space {
                    output.push(' ');
                }
                output.extend(ch.to_lowercase());
                space = false;
            }
            _ => space = !output.is_empty(),
        }
    }
    output
}

pub fn normalize_units(units: &[u16]) -> Result<String, std::string::FromUtf16Error> {
    String::from_utf16(units).map(|text| normalize(Some(&text)))
}
