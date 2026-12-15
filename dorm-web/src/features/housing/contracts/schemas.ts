import { z } from 'zod';

export const MAX_MONTHS = 12;

/** Cộng tháng cho chuỗi yyyy-MM-dd, lùi về cuối tháng nếu thiếu ngày (giống DateOnly.AddMonths của server). */
export function addMonths(date: string, months: number): string {
  const [y, m, d] = date.split('-').map(Number);
  const lastDay = new Date(Date.UTC(y, m - 1 + months + 1, 0)).getUTCDate();
  return new Date(Date.UTC(y, m - 1 + months, Math.min(d, lastDay))).toISOString().slice(0, 10);
}

const date = (label: string) =>
  z
    .string()
    .regex(/^\d{4}-\d{2}-\d{2}$/, `${label} is required.`)
    .refine((v) => v >= '2000-01-01' && v <= '2100-12-31', `${label} must be between 2000 and 2100.`);

/** BR-13, khớp CreateContractRequestValidator. */
export const periodSchema = z
  .object({ startDate: date('Start date'), endDate: date('End date') })
  .superRefine(({ startDate, endDate }, ctx) => {
    // Thiếu hoặc sai định dạng thì lỗi đã báo ở từng ô; không tính ngày trên chuỗi rỗng.
    if (!/^\d{4}-\d{2}-\d{2}$/.test(startDate) || !/^\d{4}-\d{2}-\d{2}$/.test(endDate)) return;
    if (endDate <= startDate)
      ctx.addIssue({ code: 'custom', path: ['endDate'], message: 'BR-13: End date must be after the start date.' });
    else if (endDate > addMonths(startDate, MAX_MONTHS))
      ctx.addIssue({ code: 'custom', path: ['endDate'], message: `BR-13: A contract lasts at most ${MAX_MONTHS} months.` });
  });

/** BR-15: terminatedAt trong [startDate, endDate], bắt buộc lý do. */
export const terminateSchema = (startDate: string, endDate: string) =>
  z.object({
    terminatedAt: date('Termination date').refine(
      (v) => v >= startDate && v <= endDate,
      `BR-15: The date must be between ${startDate} and ${endDate}.`,
    ),
    reason: z.string().trim().min(1, 'BR-15: A reason is required.').max(1000, 'At most 1000 characters.'),
  });
