export function adultBirthDate(date: string, today = new Date()) {
  const current = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Ho_Chi_Minh",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(today);
  const [year, month, day] = current.split("-").map(Number);
  const birthday = new Date(`${date}T00:00:00Z`);
  if (
    !/^\d{4}-\d{2}-\d{2}$/.test(date) ||
    Number.isNaN(birthday.getTime()) ||
    birthday.toISOString().slice(0, 10) !== date
  )
    return false;
  return (
    date <=
    `${year - 18}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`
  );
}
