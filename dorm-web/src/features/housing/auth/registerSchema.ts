import { z } from 'zod';

/** Hôm nay theo giờ Việt Nam, dạng yyyy-MM-dd (cùng quy ước với server). */
export function vietnamToday(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());
}

function latestBirthDate(minAge: number): string {
  const today = vietnamToday();
  return `${Number(today.slice(0, 4)) - minAge}${today.slice(4)}`;
}

/** Độ dài khớp cấu hình bảng Residents; mật khẩu khớp mặc định của ASP.NET Core Identity. */
export const profileSchema = z.object({
  fullName: z.string().trim().min(1, 'Vui lòng nhập họ tên.').max(200, 'Tối đa 200 ký tự.'),
  dateOfBirth: z
    .string()
    .min(1, 'Vui lòng chọn ngày sinh.')
    .refine((value) => value <= latestBirthDate(16), 'Bạn phải đủ 16 tuổi.'),
  phone: z.string().trim().regex(/^0\d{9}$/, 'Số điện thoại gồm 10 chữ số, bắt đầu bằng 0.'),
  email: z.string().trim().email('Email không đúng định dạng.').max(256, 'Tối đa 256 ký tự.'),
});

export type ProfileValues = z.infer<typeof profileSchema>;

export const registerSchema = profileSchema
  .extend({
    studentCode: z.string().trim().min(1, 'Vui lòng nhập mã sinh viên.').max(30, 'Tối đa 30 ký tự.'),
    password: z
      .string()
      .min(8, 'Mật khẩu tối thiểu 8 ký tự.')
      .regex(/[a-z]/, 'Cần ít nhất một chữ thường.')
      .regex(/[A-Z]/, 'Cần ít nhất một chữ hoa.')
      .regex(/\d/, 'Cần ít nhất một chữ số.')
      .regex(/[^a-zA-Z0-9]/, 'Cần ít nhất một ký tự đặc biệt.'),
    confirmPassword: z.string().min(1, 'Vui lòng nhập lại mật khẩu.'),
  })
  .refine((values) => values.password === values.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Mật khẩu nhập lại không khớp.',
  });

export type RegisterFormValues = z.infer<typeof registerSchema>;
