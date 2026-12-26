发布日期：2026-12-27

## Fixed
- Dark Candle: stop overwriting `UnplayableReason` for all cards in `CardModel.CanPlay`, so cards lacking energy or stars turn their cost number red again instead of showing the unplayable red slash; also remove the `Unplayable` keyword properly when applying Dark Candle.
