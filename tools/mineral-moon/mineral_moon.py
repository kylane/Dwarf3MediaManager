#!/usr/bin/env python3
"""Mineral moon from one stacked colour image (FITS, TIFF, PNG or JPEG).

Needs numpy and opencv-python-headless.
"""
import argparse
import os
import sys

import cv2
import numpy as np


def imread(path):
    # cv2.imread and imwrite fail on non-ASCII Windows paths, so go through numpy
    return cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_UNCHANGED)


def imwrite(path, img):
    ok, buf = cv2.imencode(os.path.splitext(path)[1], img)
    if not ok:
        sys.exit('Could not encode ' + path)
    buf.tofile(path)


def read_fits(path):
    """Minimal reader for the primary image of a simple FITS file."""
    head = {}
    with open(path, 'rb') as f:
        done = False
        while not done:
            block = f.read(2880)
            if len(block) < 2880:
                sys.exit('Truncated FITS header in ' + path)
            for i in range(0, 2880, 80):
                card = block[i:i + 80].decode('ascii', 'replace')
                if card.startswith('END '):
                    done = True
                    break
                if card[8:10] == '= ':
                    value = card[10:].strip()
                    value = value[1:].split("'")[0] if value.startswith("'") else value.split('/')[0]
                    head[card[:8].strip()] = value.strip()
        shape = [int(head[f'NAXIS{n}']) for n in range(int(head['NAXIS']), 0, -1)]
        dtype = {8: '>u1', 16: '>i2', 32: '>i4', -32: '>f4', -64: '>f8'}[int(head['BITPIX'])]
        data = np.fromfile(f, dtype, int(np.prod(shape)))
    data = data.reshape(shape).astype(np.float32)
    data = data * float(head.get('BSCALE', 1)) + float(head.get('BZERO', 0))
    return data, head


def load(path):
    """Return linear RGB float32 in 0..1 and the FITS filter name (or '')."""
    if path.lower().endswith(('.fits', '.fit', '.fts')):
        data, head = read_fits(path)
        filt = str(head.get('FILTER', '')).strip()
        full = 65535.0 if int(head['BITPIX']) > 0 else max(1.0, float(np.nanmax(data)))
        if data.ndim == 2:
            pattern = str(head.get('BAYERPAT', '')).strip().upper()
            codes = {'RGGB': cv2.COLOR_BayerBG2RGB, 'BGGR': cv2.COLOR_BayerRG2RGB,
                     'GRBG': cv2.COLOR_BayerGB2RGB, 'GBRG': cv2.COLOR_BayerGR2RGB}
            if pattern not in codes:
                sys.exit('Mono FITS without a Bayer pattern: no colour to work with.')
            raw = np.clip(data / full * 65535, 0, 65535).astype(np.uint16)
            rgb = cv2.cvtColor(raw, codes[pattern]).astype(np.float32) / 65535
        else:
            rgb = np.moveaxis(data[:3], 0, -1).astype(np.float32) / full
        return np.nan_to_num(rgb), filt
    img = imread(path)
    if img is None or img.ndim != 3:
        sys.exit('Could not read a colour image from ' + path)
    rgb = img[..., 2::-1].astype(np.float32)
    rgb /= 65535 if img.dtype == np.uint16 else 255 if img.dtype == np.uint8 else max(1.0, rgb.max())
    if img.dtype == np.uint8:
        rgb = rgb ** 2.2  # display-encoded, so undo the gamma
    return rgb, ''


def find_disc(lum):
    mask = (lum > 0.2 * np.percentile(lum, 99.5)).astype(np.uint8)
    count, labels, stats, _ = cv2.connectedComponentsWithStats(mask)
    if count < 2:
        sys.exit('No bright disc found.')
    biggest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    contours, _ = cv2.findContours((labels == biggest).astype(np.uint8),
                                   cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    out = np.zeros_like(mask)
    cv2.drawContours(out, contours, -1, 1, cv2.FILLED)
    return out


def add_detail(tone, path, mask, size):
    """Keep the broad tones of `tone`, take fine detail from a second image of the same stack."""
    rgb, _ = load(path)
    if rgb.shape[:2] != tone.shape:
        sys.exit('The --detail image must have the same pixel dimensions as the input.')
    far = cv2.dilate(mask, np.ones((31, 31), np.uint8)) == 0
    if far.mean() > 0.05:
        rgb = np.clip(rgb - np.median(rgb[far], axis=0), 0, None).astype(np.float32)
    lum = rgb @ np.float32([0.25, 0.5, 0.25])
    other = np.clip(lum / np.percentile(lum[mask > 0], 99.8) * 0.94, 0, 1) ** 1.25
    fine = other - cv2.GaussianBlur(other, (0, 0), max(0.8, size * 0.0022))
    other = np.clip(other + 0.8 * fine * cv2.erode(mask.astype(np.float32), np.ones((9, 9))), 0, 1)

    (dx, dy), response = cv2.phaseCorrelate(tone.astype(np.float64), other.astype(np.float64))
    if response < 0.3 or max(abs(dx), abs(dy)) > 5:
        sys.exit('The --detail image does not line up with the input. Use the same stack.')
    other = cv2.warpAffine(other, np.float32([[1, 0, -dx], [0, 1, -dy]]),
                           other.shape[::-1], flags=cv2.INTER_CUBIC)

    sigma = max(2.0, size * 0.008)
    merged = cv2.GaussianBlur(tone, (0, 0), sigma) + other - cv2.GaussianBlur(other, (0, 0), sigma)
    k = max(3, int(size * 0.02) | 1)
    inner = cv2.GaussianBlur(cv2.erode(mask.astype(np.float32), np.ones((k, k), np.uint8)), (0, 0), 4)
    return np.clip(tone * (1 - inner) + merged * inner, 0, 1)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('input')
    ap.add_argument('--out', default='.')
    ap.add_argument('--subtle', type=float, default=8)
    ap.add_argument('--vivid', type=float, default=13)
    ap.add_argument('--no-crop', action='store_true')
    ap.add_argument('--detail', help='sharper render of the same stack, used for fine detail only')
    ap.add_argument('--hero', help='also save the vivid version as this JPEG')
    args = ap.parse_args()

    rgb, filt = load(args.input)
    if filt and filt.upper() != 'VIS':
        print(f'WARNING: filter is "{filt}". Colour is only meaningful for broadband data.')
    height, width = rgb.shape[:2]
    clipped = rgb >= 0.995

    mask = find_disc(rgb.mean(axis=2))
    x, y, w, h = cv2.boundingRect(mask)
    size = max(w, h)
    if size < 300:
        print(f'WARNING: the Moon is only {size} px across, so expect little colour detail.')
    print(f'Disc {w} x {h} px, clipped pixels per channel {clipped.sum((0, 1)).tolist()}')

    # Sky offset, measured well away from the disc's glow
    far = cv2.dilate(mask, np.ones((31, 31), np.uint8)) == 0
    if far.mean() > 0.05:
        rgb = np.clip(rgb - np.median(rgb[far], axis=0), 0, None).astype(np.float32)

    # White balance on the Moon itself, using unclipped pixels only
    good = (mask > 0) & ~clipped.any(axis=2) & (rgb[..., 1] > 0.05)
    if good.sum() < 1000:
        sys.exit('Too little unclipped Moon to balance. Use a shorter exposure.')
    gains = np.array([1 / np.median(rgb[..., i][good] / rgb[..., 1][good]) for i in range(3)])
    print('White balance gains R, G, B:', np.round(gains, 3).tolist())
    if np.allclose(rgb[..., 0][good], rgb[..., 1][good], atol=1e-4) and \
       np.allclose(rgb[..., 2][good], rgb[..., 1][good], atol=1e-4):
        sys.exit('All three channels are identical: this is a mono image.')
    rgb = rgb * gains.astype(np.float32)

    # Rebuild clipped channels from the channels that did not clip
    n_ok = (~clipped).sum(axis=2)
    estimate = (rgb * ~clipped).sum(axis=2) / np.maximum(n_ok, 1)
    for i in range(3):
        fix = clipped[..., i] & (n_ok > 0)
        rgb[..., i][fix] = np.maximum(rgb[..., i][fix], estimate[fix])

    # Line red and blue up with green (atmospheric colour fringe)
    green = rgb[..., 1].astype(np.float64)
    for i in (0, 2):
        (dx, dy), _ = cv2.phaseCorrelate(green, rgb[..., i].astype(np.float64))
        if max(abs(dx), abs(dy)) < 3:
            rgb[..., i] = cv2.warpAffine(rgb[..., i], np.float32([[1, 0, -dx], [0, 1, -dy]]),
                                         (width, height), flags=cv2.INTER_CUBIC)

    weights = np.float32([0.25, 0.5, 0.25])
    lum = rgb @ weights
    lum = lum / np.percentile(lum[mask > 0], 99.8) * 0.94

    # Colour from a smoothed copy, detail from the sharp brightness layer
    mf = mask.astype(np.float32)
    sigma = max(1.0, size * 0.007)
    den = cv2.GaussianBlur(mf, (0, 0), sigma) + 1e-6
    smooth = cv2.GaussianBlur(rgb * mf[..., None], (0, 0), sigma) / den[..., None]
    ratio = smooth / ((smooth @ weights)[..., None] + 1e-3)
    ratio /= np.median(ratio[mask > 0], axis=0)

    def shrink(fraction):
        k = max(3, int(size * fraction) | 1)
        return cv2.erode(mf, np.ones((k, k), np.uint8))

    tone = np.clip(lum, 0, 1) ** 1.25
    detail = tone - cv2.GaussianBlur(tone, (0, 0), max(0.8, size * 0.0022))
    tone = np.clip(tone + 0.8 * detail * shrink(0.012), 0, 1)
    fade = cv2.GaussianBlur(shrink(0.023), (0, 0), sigma)
    if args.detail:
        try:
            tone = add_detail(tone, args.detail, mask, size)
        except SystemExit as why:
            print(f'WARNING: extra sharpening skipped. {why}')
            args.detail = None

    side = int(size * 1.28)
    shift = np.float32([[1, 0, side // 2 - (x + w // 2)], [0, 1, side // 2 - (y + h // 2)]])
    os.makedirs(args.out, exist_ok=True)
    stem = os.path.splitext(os.path.basename(args.input))[0]
    for name, boost in (('subtle', args.subtle), ('vivid', args.vivid)):
        colour = np.clip(1 + boost * (ratio - 1) * fade[..., None], 0, None)
        colour /= (colour @ weights)[..., None] + 1e-6
        img = (np.clip(tone[..., None] * colour, 0, 1) * 65535).astype(np.uint16)
        if not args.no_crop:
            img = cv2.warpAffine(img, shift, (side, side))
        base = os.path.join(args.out, f'{stem} mineral {name}' + (' sharper' if args.detail else ''))
        imwrite(base + '.tif', img[..., ::-1])
        eight = (img[..., ::-1] / 257).round().astype(np.uint8)
        imwrite(base + '.png', eight)
        if name == 'vivid':
            if args.hero:
                imwrite(args.hero, eight)
            share = cv2.resize(eight, None, fx=2, fy=2, interpolation=cv2.INTER_LANCZOS4)
            imwrite(os.path.join(args.out, 'share.png'), share)
        print('Wrote', base + '.png and .tif')


if __name__ == '__main__':
    main()
