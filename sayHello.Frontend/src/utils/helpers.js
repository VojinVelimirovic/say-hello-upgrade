import { format, isToday, isYesterday, isSameDay } from "date-fns";

function parseDate(isoDateString) {
  if (!isoDateString) return null;

  let normalizedDate = isoDateString;
  if (isoDateString.match(/T\d{2}:\d{2}:\d{2}\.\d{2}$/)) {
    normalizedDate = isoDateString + "0";
  }

  const date = new Date(normalizedDate);
  return isNaN(date) ? null : date;
}

export function formatTime(isoDateString) {
  const date = parseDate(isoDateString);
  if (!date) return "Invalid Date";

  return format(date, "h:mma").toLowerCase();
}

export function formatDay(isoDateString) {
  const date = parseDate(isoDateString);
  if (!date) return "";
  if (isToday(date)) return "Today";
  if (isYesterday(date)) return "Yesterday";
  return format(date, "d MMM yyyy");
}

export function isSameDayIso(a, b) {
  const dateA = parseDate(a);
  const dateB = parseDate(b);
  return !!dateA && !!dateB && isSameDay(dateA, dateB);
}