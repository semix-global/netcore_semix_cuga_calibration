"""Unbinned Gaussian KDE peak finding for a list of scalar responses.

As a process: send one UTF-8 JSON object on stdin and close the pipe.
Input: {"responses": [1700.0, 1700.25], "bandwidth": 6.0}
Success: one JSON result on stdout. Errors go to stderr with a nonzero exit.
As a module: find_peaks(responses, bandwidth=6.0) returns the same dictionary.
"""

import json
import math
from numbers import Real
import sys

import numpy as np


_RESOLUTION = 1e-5  # In bandwidth units, as in the B4 C# implementation.


def _is_number(value):
    return isinstance(value, Real) and not isinstance(value, bool)


def _samples_array(responses):
    if isinstance(responses, np.ndarray):
        if responses.ndim != 1 or responses.dtype.kind not in "iuf":
            raise ValueError("responses must be a one-dimensional array of numbers")
        samples = np.asarray(responses, dtype=np.float64)
    else:
        if isinstance(responses, (str, bytes, dict)) or responses is None:
            raise ValueError("responses must be a sequence of numbers")
        values = list(responses)
        if not all(_is_number(value) for value in values):
            raise ValueError("every response must be a number")
        samples = np.asarray(values, dtype=np.float64)
    if not np.isfinite(samples).all():
        raise ValueError("every response must be finite")
    return samples


class _GaussianModes:
    def __init__(self, positions):
        self.positions = positions  # Sorted, relative to the minimum, in units of h.
        self.fourth_bound = 3.0 * len(positions)

    def _kernel(self, x):
        # Beyond 40 standard deviations a Gaussian underflows in binary64.
        start = self.positions.searchsorted(x - 40.0)
        end = self.positions.searchsorted(x + 40.0, side="right")
        u = self.positions[start:end] - x
        squares = u * u
        return u, squares, np.exp(-0.5 * squares)

    def height(self, x):
        return float(self._kernel(x)[2].sum())

    def slope(self, x):
        u, _, weights = self._kernel(x)
        return float((u * weights).sum())

    def _refine(self, left, right, left_slope, right_slope):
        if left_slope == 0.0:
            return left
        if right_slope == 0.0:
            return right
        for _ in range(50):
            if right - left <= 1e-9:
                break
            mid = left + 0.5 * (right - left)
            slope = self.slope(mid)
            if slope == 0.0:
                return mid
            if slope > 0.0:
                left = mid
            else:
                right = mid
        return left + 0.5 * (right - left)

    def _scan(self, left, right, left_slope, right_slope, roots):
        radius = 0.5 * (right - left)
        mid = left + radius
        u, squares, weights = self._kernel(mid)
        first_derivative = u * weights
        slope = float(first_derivative.sum())
        curvature = float(((squares - 1.0) * weights).sum())
        third = float(((squares - 3.0) * first_derivative).sum())
        # Taylor bounds from |K''''| <= 3 rule out maxima throughout an interval.
        curvature_change = radius * (abs(third) + 0.5 * self.fourth_bound * radius)
        slope_change = radius * (
            abs(curvature) + radius * (0.5 * abs(third) + self.fourth_bound * radius / 6.0)
        )
        if curvature > curvature_change or abs(slope) > slope_change:
            return
        if curvature < -curvature_change or right - left <= _RESOLUTION:
            if left_slope >= 0.0 and right_slope <= 0.0:
                root = self._refine(left, right, left_slope, right_slope)
                if not roots or root - roots[-1] > 2.0 * _RESOLUTION:
                    roots.append(root)
            return
        self._scan(left, mid, left_slope, slope, roots)
        self._scan(mid, right, slope, right_slope, roots)

    def find(self):
        roots = []
        # All kernels are convex farther than h from every sample. Skip those gaps.
        cuts = np.flatnonzero(np.diff(self.positions) > 4.0) + 1
        for group in np.split(self.positions, cuts):
            left = float(group[0]) - 1.25
            end = float(group[-1]) + 1.25
            left_slope = self.slope(left)
            while left < end:
                right = min(end, left + 0.5)
                right_slope = self.slope(right)
                self._scan(left, right, left_slope, right_slope, roots)
                left, left_slope = right, right_slope
        if not roots:
            raise ArithmeticError("no resolvable maximum in the KDE")
        return roots


def find_peaks(responses, bandwidth=6.0):
    """Estimate modes from valid, unrounded patch means; each patch counts once.

    Positions and peak_separation are in response codes. Densities integrate to
    one over the response axis. peak_response is None for empty input or a tie.
    peaks is in decreasing density order; top_peaks is in position order.
    """
    if not _is_number(bandwidth) or not math.isfinite(bandwidth) or bandwidth <= 0:
        raise ValueError("bandwidth must be a positive finite number")
    bandwidth = float(bandwidth)
    samples = _samples_array(responses)
    count = len(samples)
    peaks = []
    if count:
        origin = float(samples.min())
        scale = (1.0 / math.sqrt(2.0 * math.pi)) / bandwidth
        if not math.isfinite(scale):
            raise ValueError("peak density exceeds double precision range")
        if origin == samples.max():
            peaks.append({"position": origin, "density": scale})
        else:
            with np.errstate(over="ignore"):
                positions = np.sort((samples - origin) / bandwidth)
            span = float(positions[-1])
            if not math.isfinite(span) or span + _RESOLUTION == span:
                raise ValueError("response span is too large for this bandwidth")
            search = _GaussianModes(positions)
            for root in search.find():
                position = origin + bandwidth * root
                density = (search.height(root) / count) * scale
                if not math.isfinite(position):
                    raise ValueError("peak position exceeds double precision range")
                peaks.append({"position": position, "density": density})
            peaks.sort(key=lambda peak: (-peak["density"], peak["position"]))

    top = []
    if peaks:
        height = peaks[0]["density"]
        top = sorted((p for p in peaks if height - p["density"] <= 1e-12 * height),
                     key=lambda peak: peak["position"])
    return {
        "sample_count": count,
        "bandwidth": bandwidth,
        "peak_response": top[0]["position"] if len(top) == 1 else None,
        "peaks": peaks,
        "top_peaks": top,
        "second_to_first_ratio": peaks[1]["density"] / peaks[0]["density"] if len(peaks) > 1 else None,
        "peak_separation": abs(peaks[0]["position"] - peaks[1]["position"]) if len(peaks) > 1 else None,
    }


def main():
    try:
        request = json.loads(sys.stdin.buffer.read().decode("utf-8-sig"))
        if not isinstance(request, dict) or not isinstance(request.get("responses"), list):
            raise ValueError("expected a JSON object with a responses array")
        result = find_peaks(request["responses"], request.get("bandwidth", 6.0))
        output = json.dumps(result, allow_nan=False, separators=(",", ":"))
    except (ValueError, TypeError, ArithmeticError) as error:
        print(f"Histogram peak: {error}", file=sys.stderr)
        return 1
    print(output)
    return 0


if __name__ == "__main__":
    sys.exit(main())