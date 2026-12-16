"""Schedule window math: fixed HH:MM windows (midnight-wrapping) and
sunrise/sunset windows from a small stdlib solar-position calculation."""
import math
from datetime import datetime, timedelta


def parse_hhmm(s):
    h, m = s.split(":")
    return int(h) * 60 + int(m)


def in_fixed_window(now_minutes, start_minutes, end_minutes):
    """True if now is inside [start, end); window may wrap past midnight."""
    if start_minutes == end_minutes:
        return False
    if start_minutes < end_minutes:
        return start_minutes <= now_minutes < end_minutes
    return now_minutes >= start_minutes or now_minutes < end_minutes


def window_factor(now_minutes, start_minutes, end_minutes, transition_minutes):
    """0 outside, 1 inside, linear ramp over transition_minutes at both edges.

    For wrapping windows the ramp is measured from the start edge and into
    the end edge along the wrapped timeline.
    """
    if transition_minutes <= 0:
        return 1.0 if in_fixed_window(now_minutes, start_minutes, end_minutes) else 0.0
    total = (end_minutes - start_minutes) % (24 * 60)
    if total == 0:
        return 0.0
    pos = (now_minutes - start_minutes) % (24 * 60)
    if pos >= total:
        # Outside: ramp-down continues for transition_minutes past the end.
        past_end = pos - total
        if past_end < transition_minutes:
            return max(0.0, 1.0 - past_end / transition_minutes)
        # Ramp-up begins transition_minutes before the start (pos near 1440).
        until_start = (24 * 60) - pos
        if until_start < transition_minutes:
            return max(0.0, 1.0 - until_start / transition_minutes)
        return 0.0
    if pos < transition_minutes:
        return pos / transition_minutes
    if total - pos < transition_minutes:
        return (total - pos) / transition_minutes
    return 1.0


def _sun_event_utc(date, lat_deg, lon_deg, rising):
    """Approximate sunrise/sunset (UTC minutes from midnight of `date`).

    Standard low-precision solar calculation (declination + hour angle at
    zenith 90.833°). Accuracy is a few minutes — plenty for dimming windows.
    """
    n = date.timetuple().tm_yday
    lng_hour = lon_deg / 15.0
    if rising:
        t = n + (6 - lng_hour) / 24.0
    else:
        t = n + (18 - lng_hour) / 24.0
    m = (0.9856 * t) - 3.289
    l = m + (1.916 * math.sin(math.radians(m))
             + 0.020 * math.sin(math.radians(2 * m)) + 282.634) % 360
    ra = math.degrees(math.atan(0.91764 * math.tan(math.radians(l)))) % 360
    ra += (math.floor(l / 90) * 90) - (math.floor(ra / 90) * 90)
    ra /= 15.0
    sin_dec = 0.39782 * math.sin(math.radians(l))
    cos_dec = math.cos(math.asin(sin_dec))
    cos_h = ((math.cos(math.radians(90.833))
              - sin_dec * math.sin(math.radians(lat_deg)))
             / (cos_dec * math.cos(math.radians(lat_deg))))
    if cos_h > 1 or cos_h < -1:
        return None  # polar day/night: no event today
    h_deg = 360 - math.degrees(math.acos(cos_h)) if rising else math.degrees(math.acos(cos_h))
    h = h_deg / 15.0
    local_mean = h + ra - 0.06571 * t - 6.622
    utc = local_mean - lng_hour
    return int(round((utc % 24) * 60))


def schedule_window(schedule, now):
    """Return (start_minute, end_minute) for today's window, aware of date."""
    if schedule.mode == "sunset":
        today = now.date()
        sunset = _sun_event_utc(today, schedule.latitude, schedule.longitude, rising=False)
        sunrise = _sun_event_utc(today, schedule.latitude, schedule.longitude, rising=True)
        if sunset is None or sunrise is None:
            return (parse_hhmm(schedule.start), parse_hhmm(schedule.end))
        start = (sunset + schedule.sunset_offset_minutes) % (24 * 60)
        end = (sunrise + schedule.sunrise_offset_minutes) % (24 * 60)
        return start, end
    return parse_hhmm(schedule.start), parse_hhmm(schedule.end)


def schedule_factor(schedule, now):
    if not schedule.enabled:
        return 0.0
    start, end = schedule_window(schedule, now)
    now_min = now.hour * 60 + now.minute + now.second / 60.0
    return window_factor(now_min, start, end, schedule.transition_minutes)
