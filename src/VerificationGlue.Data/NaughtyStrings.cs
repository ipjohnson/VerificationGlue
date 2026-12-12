// The strings of NaughtyStrings.All are a selection from the Big List of Naughty Strings,
// https://github.com/minimaxir/big-list-of-naughty-strings, blns.txt at commit 18a88989dabb06077c5740fde3f31fab36355052:
// the first six strings of each section, and the first twelve of Script Injection, in the order of the file. A character
// that is invisible, a control character or a combining mark is written as an escape. The list is under this licence:
//
// The MIT License (MIT)
//
// Copyright (c) 2015-2020 Max Woolf
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace VerificationGlue.Data;

/// <summary>The strings that the <see cref="Profiles.Hostile"/> profile draws, from the Big List of Naughty Strings.</summary>
internal static class NaughtyStrings
{
    public static readonly string[] All =
    [
        // Reserved Strings
        "undefined",
        "undef",
        "null",
        "NULL",
        "(null)",
        "nil",
        // Numeric Strings
        "0",
        "1",
        "1.00",
        "$1.00",
        "1/2",
        "1E2",
        // Special Characters
        ",./;'[]\\-=",
        "<>?:\"{}|_+",
        "!@#$%^&*()`~",
        // Non-whitespace C0 controls
        "\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F\u007F",
        // Non-whitespace C1 controls
        "\u0080\u0081\u0082\u0083\u0084\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F",
        // Whitespace
        "\u0009\u000B\u000C \u0085\u00A0\u1680\u2002\u2003\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u200B\u2028\u2029\u202F\u205F\u3000",
        // Unicode additional control characters
        "\u00AD\u0600\u0601\u0602\u0603\u0604\u0605\u061C\u06DD\u070F\u180E\u200B\u200C\u200D\u200E\u200F\u202A\u202B\u202C\u202D\u202E\u2060\u2061\u2062\u2063\u2064\u2066\u2067\u2068\u2069\u206A\u206B\u206C\u206D\u206E\u206F\uFEFF\uFFF9\uFFFA\uFFFB\U000110BD\U0001BCA0\U0001BCA1\U0001BCA2\U0001BCA3\U0001D173\U0001D174\U0001D175\U0001D176\U0001D177\U0001D178\U0001D179\U0001D17A\U000E0001\U000E0020\U000E0021\U000E0022\U000E0023\U000E0024\U000E0025\U000E0026\U000E0027\U000E0028\U000E0029\U000E002A\U000E002B\U000E002C\U000E002D\U000E002E\U000E002F\U000E0030\U000E0031\U000E0032\U000E0033\U000E0034\U000E0035\U000E0036\U000E0037\U000E0038\U000E0039\U000E003A\U000E003B\U000E003C\U000E003D\U000E003E\U000E003F\U000E0040\U000E0041\U000E0042\U000E0043\U000E0044\U000E0045\U000E0046\U000E0047\U000E0048\U000E0049\U000E004A\U000E004B\U000E004C\U000E004D\U000E004E\U000E004F\U000E0050\U000E0051\U000E0052\U000E0053\U000E0054\U000E0055\U000E0056\U000E0057\U000E0058\U000E0059\U000E005A\U000E005B\U000E005C\U000E005D\U000E005E\U000E005F\U000E0060\U000E0061\U000E0062\U000E0063\U000E0064\U000E0065\U000E0066\U000E0067\U000E0068\U000E0069\U000E006A\U000E006B\U000E006C\U000E006D\U000E006E\U000E006F\U000E0070\U000E0071\U000E0072\U000E0073\U000E0074\U000E0075\U000E0076\U000E0077\U000E0078\U000E0079\U000E007A\U000E007B\U000E007C\U000E007D\U000E007E\U000E007F",
        // "Byte order marks", U+FEFF and U+FFFE, each on its own line
        "\uFEFF",
        "\uFFFE",
        // Unicode Symbols
        "Ω≈ç√∫˜µ≤≥÷",
        "åß∂ƒ©˙∆˚¬…æ",
        "œ∑´®†¥¨ˆøπ“‘",
        "¡™£¢∞§¶•ªº–≠",
        "¸˛Ç◊ı˜Â¯˘¿",
        "ÅÍÎÏ˝ÓÔ\uF8FFÒÚÆ☃",
        // Unicode Subscript/Superscript/Accents
        "⁰⁴⁵",
        "₀₁₂",
        "⁰⁴⁵₀₁₂",
        "ด\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47 ด\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47 ด\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47\u0E47\u0E49\u0E49\u0E49\u0E49\u0E49\u0E47\u0E47\u0E47\u0E47",
        // Quotation Marks
        "'",
        "\"",
        "''",
        "\"\"",
        "'\"'",
        "\"''''\"'\"",
        // Two-Byte Characters
        "田中さんにあげて下さい",
        "パーティーへ行かないか",
        "和製漢語",
        "部落格",
        "사회과학원 어학연구소",
        "찦차를 타고 온 펲시맨과 쑛다리 똠방각하",
        // Strings which contain two-byte letters
        "𐐜 𐐔𐐇𐐝𐐀𐐡𐐇𐐓 𐐙𐐊𐐡𐐝𐐓/𐐝𐐇𐐗𐐊𐐤𐐔 𐐒𐐋𐐗 𐐒𐐌 𐐜 𐐡𐐀𐐖𐐇𐐤𐐓𐐝 𐐱𐑂 𐑄 𐐔𐐇𐐝𐐀𐐡𐐇𐐓 𐐏𐐆𐐅𐐤𐐆𐐚𐐊𐐡𐐝𐐆𐐓𐐆",
        // Special Unicode Characters Union
        "表ポあA鷗ŒéＢ逍Üßªąñ丂㐀𠀀",
        // Changing length when lowercased
        "Ⱥ",
        "Ⱦ",
        // Japanese Emoticons
        "ヽ༼ຈل\u035Cຈ༽ﾉ ヽ༼ຈل\u035Cຈ༽ﾉ",
        "(｡◕ ∀ ◕｡)",
        "｀ｨ(´∀｀∩",
        "__ﾛ(,_,*)",
        "・(￣∀￣)・:*:",
        "ﾟ･✿ヾ╲(｡◕‿◕｡)╱✿･ﾟ",
        // Emoji
        "😍",
        "👩🏽",
        "👨\u200D🦰 👨🏿\u200D🦰 👨\u200D🦱 👨🏿\u200D🦱 🦹🏿\u200D♂\uFE0F",
        "👾 🙇 💁 🙅 🙆 🙋 🙎 🙍",
        "🐵 🙈 🙉 🙊",
        "❤\uFE0F 💔 💌 💕 💞 💓 💗 💖 💘 💝 💟 💜 💛 💚 💙",
        // Regional Indicator Symbols
        "🇺🇸🇷🇺🇸 🇦🇫🇦🇲🇸",
        "🇺🇸🇷🇺🇸🇦🇫🇦🇲",
        "🇺🇸🇷🇺🇸🇦",
        // Unicode Numbers
        "１２３",
        "١٢٣",
        // Right-To-Left Strings
        "ثم نفس سقطت وبالتحديد،, جزيرتي باستخدام أن دنو. إذ هنا؟ الستار وتنصيب كان. أه\u0651ل ايطاليا، بريطانيا-فرنسا قد أخذ. سليمان، إتفاقية بين ما, يذكر الحدود أي بعد, معاملة بولندا، الإطلاق عل إيو.",
        "ב\u05B0\u05BCר\u05B5אש\u05B4\u05C1ית, ב\u05B8\u05BCר\u05B8א א\u05B1ל\u05B9ה\u05B4ים, א\u05B5ת ה\u05B7ש\u05B8\u05BC\u05C1מ\u05B7י\u05B4ם, ו\u05B0א\u05B5ת ה\u05B8א\u05B8ר\u05B6ץ",
        "ה\u05B8י\u05B0ת\u05B8הtestالصفحات الت\u0651حول",
        "﷽",
        "ﷺ",
        "م\u064Fن\u064Eاق\u064Eش\u064Eة\u064F س\u064Fب\u064Fل\u0650 ا\u0650س\u0652ت\u0650خ\u0652د\u064Eام\u0650 الل\u064F\u0651غ\u064Eة\u0650 ف\u0650ي الن\u064F\u0651ظ\u064Fم\u0650 ال\u0652ق\u064Eائ\u0650م\u064Eة\u0650 و\u064Eف\u0650يم ي\u064Eخ\u064Fص\u064E\u0651 الت\u064E\u0651ط\u0652ب\u0650يق\u064Eات\u064F ال\u0652حاس\u064Fوب\u0650ي\u064E\u0651ة\u064F،",
        // Ogham Text
        "᚛ᚄᚓᚐᚋᚒᚄ\u1680ᚑᚄᚂᚑᚏᚅ᚜",
        "᚛\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680\u1680᚜",
        // Trick Unicode
        "\u202A\u202Atest\u202A",
        "\u202Btest\u202B",
        "\u2029test\u2029",
        "test\u2060test\u202B",
        "\u2066test\u2067",
        // Zalgo Text
        "Ṱ\u033A\u033A\u0315o\u035E \u0337i\u0332\u032C\u0347\u032A\u0359n\u031D\u0317\u0355v\u031F\u031C\u0318\u0326\u035Fo\u0336\u0319\u0330\u0320kè\u035A\u032E\u033A\u032A\u0339\u0331\u0324 \u0316t\u031D\u0355\u0333\u0323\u033B\u032A\u035Eh\u033C\u0353\u0332\u0326\u0333\u0318\u0332e\u0347\u0323\u0330\u0326\u032C\u034E \u0322\u033C\u033B\u0331\u0318h\u035A\u034E\u0359\u031C\u0323\u0332\u0345i\u0326\u0332\u0323\u0330\u0324v\u033B\u034De\u033A\u032D\u0333\u032A\u0330-m\u0322i\u0345n\u0316\u033A\u031E\u0332\u032F\u0330d\u0335\u033C\u031F\u0359\u0329\u033C\u0318\u0333 \u031E\u0325\u0331\u0333\u032Dr\u031B\u0317\u0318e\u0359p\u0360r\u033C\u031E\u033B\u032D\u0317e\u033A\u0320\u0323\u035Fs\u0318\u0347\u0333\u034D\u031D\u0349e\u0349\u0325\u032F\u031E\u0332\u035A\u032C\u035Cǹ\u032C\u034E\u034E\u031F\u0316\u0347\u0324t\u034D\u032C\u0324\u0353\u033C\u032D\u0358\u0345i\u032A\u0331n\u0360g\u0334\u0349 \u034F\u0349\u0345c\u032C\u031Fh\u0361a\u032B\u033B\u032F\u0358o\u032B\u031F\u0316\u034D\u0319\u031D\u0349s\u0317\u0326\u0332.\u0328\u0339\u0348\u0323",
        "\u0321\u0353\u031E\u0345I\u0317\u0318\u0326\u035Dn\u0347\u0347\u0359v\u032E\u032Bok\u0332\u032B\u0319\u0348i\u0316\u0359\u032D\u0339\u0320\u031En\u0321\u033B\u032E\u0323\u033Ag\u0332\u0348\u0359\u032D\u0359\u032C\u034E \u0330t\u0354\u0326h\u031E\u0332e\u0322\u0324 \u034D\u032C\u0332\u0356f\u0334\u0318\u0355\u0323è\u0356ẹ\u0325\u0329l\u0356\u0354\u035Ai\u0353\u035A\u0326\u0360n\u0356\u034D\u0317\u0353\u0333\u032Eg\u034D \u0328o\u035A\u032A\u0361f\u0318\u0323\u032C \u0316\u0318\u0356\u031F\u0359\u032Ec\u0489\u0354\u032B\u0356\u0353\u0347\u0356\u0345h\u0335\u0324\u0323\u035A\u0354á\u0317\u033C\u0355\u0345o\u033C\u0323\u0325s\u0331\u0348\u033A\u0316\u0326\u033B\u0362.\u031B\u0316\u031E\u0320\u032B\u0330",
        "\u0317\u033A\u0356\u0339\u032F\u0353Ṯ\u0324\u034D\u0325\u0347\u0348h\u0332\u0301e\u034F\u0353\u033C\u0317\u0319\u033C\u0323\u0354 \u0347\u031C\u0331\u0320\u0353\u034D\u0345N\u0355\u0360e\u0317\u0331z\u0318\u031D\u031C\u033A\u0359p\u0324\u033A\u0339\u034D\u032F\u035Ae\u0320\u033B\u0320\u035Cr\u0328\u0324\u034D\u033A\u0316\u0354\u0316\u0316d\u0320\u031F\u032D\u032C\u031D\u035Fi\u0326\u0356\u0329\u0353\u0354\u0324a\u0320\u0317\u032C\u0349\u0319n\u035A\u035C \u033B\u031E\u0330\u035A\u0345h\u0335\u0349i\u0333\u031Ev\u0322\u0347ḙ\u034E\u035F-\u0489\u032D\u0329\u033C\u0354m\u0324\u032D\u032Bi\u0355\u0347\u031D\u0326n\u0317\u0359ḍ\u031F \u032F\u0332\u0355\u035Eǫ\u031F\u032F\u0330\u0332\u0359\u033B\u031Df \u032A\u0330\u0330\u0317\u0316\u032D\u0318\u0358c\u0326\u034D\u0332\u031E\u034D\u0329\u0319ḥ\u035Aa\u032E\u034E\u031F\u0319\u035Cơ\u0329\u0339\u034Es\u0324.\u031D\u031D \u0489Z\u0321\u0316\u031C\u0356\u0330\u0323\u0349\u031Ca\u0356\u0330\u0359\u032C\u0361l\u0332\u032B\u0333\u034D\u0329g\u0321\u031F\u033C\u0331\u035A\u031E\u032C\u0345o\u0317\u035C.\u031F",
        "\u0326H\u032C\u0324\u0317\u0324\u035De\u035C \u031C\u0325\u031D\u033B\u034D\u031F\u0301w\u0315h\u0316\u032F\u0353o\u031D\u0359\u0316\u034E\u0331\u032E \u0489\u033A\u0319\u031E\u031F\u0348W\u0337\u033C\u032Da\u033A\u032A\u034Dį\u0348\u0355\u032D\u0359\u032F\u031Ct\u0336\u033C\u032Es\u0318\u0359\u0356\u0315 \u0320\u032B\u0320B\u033B\u034D\u0359\u0349\u0333\u0345e\u0335h\u0335\u032C\u0347\u032B\u0359i\u0339\u0353\u0333\u0333\u032E\u034E\u032B\u0315n\u035Fd\u0334\u032A\u031C\u0316 \u0330\u0349\u0329\u0347\u0359\u0332\u035E\u0345T\u0356\u033C\u0353\u032A\u0362h\u034F\u0353\u032E\u033Be\u032C\u031D\u031F\u0345 \u0324\u0339\u031DW\u0359\u031E\u031D\u0354\u0347\u035D\u0345a\u034F\u0353\u0354\u0339\u033C\u0323l\u0334\u0354\u0330\u0324\u031F\u0354ḽ\u032B.\u0355",
        "Z\u032E\u031E\u0320\u0359\u0354\u0345Ḁ\u0317\u031E\u0348\u033B\u0317Ḷ\u0359\u034E\u032F\u0339\u031E\u0353G\u033BO\u032D\u0317\u032E",
        // Unicode Upsidedown
        "˙ɐnbᴉlɐ ɐuƃɐɯ ǝɹolop ʇǝ ǝɹoqɐl ʇn ʇunpᴉpᴉɔuᴉ ɹodɯǝʇ poɯsnᴉǝ op pǝs 'ʇᴉlǝ ƃuᴉɔsᴉdᴉpɐ ɹnʇǝʇɔǝsuoɔ 'ʇǝɯɐ ʇᴉs ɹolop ɯnsdᴉ ɯǝɹo˥",
        "00˙Ɩ$-",
        // Unicode font
        "Ｔｈｅ ｑｕｉｃｋ ｂｒｏｗｎ ｆｏｘ ｊｕｍｐｓ ｏｖｅｒ ｔｈｅ ｌａｚｙ ｄｏｇ",
        "𝐓𝐡𝐞 𝐪𝐮𝐢𝐜𝐤 𝐛𝐫𝐨𝐰𝐧 𝐟𝐨𝐱 𝐣𝐮𝐦𝐩𝐬 𝐨𝐯𝐞𝐫 𝐭𝐡𝐞 𝐥𝐚𝐳𝐲 𝐝𝐨𝐠",
        "𝕿𝖍𝖊 𝖖𝖚𝖎𝖈𝖐 𝖇𝖗𝖔𝖜𝖓 𝖋𝖔𝖝 𝖏𝖚𝖒𝖕𝖘 𝖔𝖛𝖊𝖗 𝖙𝖍𝖊 𝖑𝖆𝖟𝖞 𝖉𝖔𝖌",
        "𝑻𝒉𝒆 𝒒𝒖𝒊𝒄𝒌 𝒃𝒓𝒐𝒘𝒏 𝒇𝒐𝒙 𝒋𝒖𝒎𝒑𝒔 𝒐𝒗𝒆𝒓 𝒕𝒉𝒆 𝒍𝒂𝒛𝒚 𝒅𝒐𝒈",
        "𝓣𝓱𝓮 𝓺𝓾𝓲𝓬𝓴 𝓫𝓻𝓸𝔀𝓷 𝓯𝓸𝔁 𝓳𝓾𝓶𝓹𝓼 𝓸𝓿𝓮𝓻 𝓽𝓱𝓮 𝓵𝓪𝔃𝔂 𝓭𝓸𝓰",
        "𝕋𝕙𝕖 𝕢𝕦𝕚𝕔𝕜 𝕓𝕣𝕠𝕨𝕟 𝕗𝕠𝕩 𝕛𝕦𝕞𝕡𝕤 𝕠𝕧𝕖𝕣 𝕥𝕙𝕖 𝕝𝕒𝕫𝕪 𝕕𝕠𝕘",
        // Script Injection
        "<script>alert(0)</script>",
        "&lt;script&gt;alert(&#39;1&#39;);&lt;/script&gt;",
        "<img src=x onerror=alert(2) />",
        "<svg><script>123<1>alert(3)</script>",
        "\"><script>alert(4)</script>",
        "'><script>alert(5)</script>",
        "><script>alert(6)</script>",
        "</script><script>alert(7)</script>",
        "< / script >< script >alert(8)< / script >",
        "\u00A0onfocus=JaVaSCript:alert(9) autofocus",
        "\" onfocus=JaVaSCript:alert(10) autofocus",
        "' onfocus=JaVaSCript:alert(11) autofocus",
        // SQL Injection
        "1;DROP TABLE users",
        "1'; DROP TABLE users-- 1",
        "' OR 1=1 -- 1",
        "' OR '1'='1",
        "'; EXEC sp_MSForEachTable 'DROP TABLE ?'; --",
        " ",
        // Server Code Injection
        "-",
        "--",
        "--version",
        "--help",
        "$USER",
        "/dev/null; touch /tmp/blns.fail ; echo",
        // Command Injection (Ruby)
        "eval(\"puts 'hello world'\")",
        "System(\"ls -al /\")",
        "`ls -al /`",
        "Kernel.exec(\"ls -al /\")",
        "Kernel.exit(1)",
        "%x('ls -al /')",
        // XXE Injection (XML)
        "<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><!DOCTYPE foo [ <!ELEMENT foo ANY ><!ENTITY xxe SYSTEM \"file:///etc/passwd\" >]><foo>&xxe;</foo>",
        // Unwanted Interpolation
        "$HOME",
        "$ENV{'HOME'}",
        "%d",
        "%s%s%s%s%s",
        "{0}",
        "%*.*s",
        // File Inclusion
        "../../../../../../../../../../../etc/passwd%00",
        "../../../../../../../../../../../etc/hosts",
        // Known CVEs and Vulnerabilities
        "() { 0; }; touch /tmp/blns.shellshock1.fail;",
        "() { _; } >_[$($())] { touch /tmp/blns.shellshock2.fail; }",
        "<<< %s(un='%s') = %u",
        "+++ATH0",
        // MSDOS/Windows Special Filenames
        "CON",
        "PRN",
        "AUX",
        "CLOCK$",
        "NUL",
        "A:",
        // IRC specific strings
        "DCC SEND STARTKEYLOGGER 0 0 0",
        // Scunthorpe Problem
        "Scunthorpe General Hospital",
        "Penistone Community Church",
        "Lightwater Country Park",
        "Jimmy Clitheroe",
        "Horniman Museum",
        "shitake mushrooms",
        // Human injection
        "If you're reading this, you've been in a coma for almost 20 years now. We're trying a new technique. We don't know where this message will end up in your dream, but we hope it works. Please wake up, we miss you.",
        // Terminal escape codes
        "Roses are \u001B[0;31mred\u001B[0m, violets are \u001B[0;34mblue. Hope you enjoy terminal hue",
        "But now...\u001B[20Cfor my greatest trick...\u001B[8m",
        "The quic\u0008\u0008\u0008\u0008\u0008\u0008k brown fo\u0007\u0007\u0007\u0007\u0007\u0007\u0007\u0007\u0007\u0007\u0007x... [Beeeep]",
        // iOS Vulnerabilities
        "Powerل\u064Fل\u064Fص\u0651ب\u064Fل\u064Fلص\u0651ب\u064Fرر\u064B \u0963 \u0963h \u0963 \u0963冗",
        "🏳0🌈\uFE0F",
        "జ\u0C4Dఞ\u200C\u0C3E",
        // Persian special characters
        "گچپژ",
        // jinja2 injection
        "{% print 'x' * 64 * 1024**3 %}",
        "{{ \"\".__class__.__mro__[2].__subclasses__()[40](\"/etc/passwd\").read() }}",
    ];
}
