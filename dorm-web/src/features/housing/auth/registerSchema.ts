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
  fullName: z.string().trim().min(1, 'Please enter your full name.').max(200, 'Maximum 200 characters.'),
  dateOfBirth: z
    .string()
    .min(1, 'Please select your date of birth.')
    .refine((value) => value <= latestBirthDate(16), 'You must be at least 16 years old.'),
  phone: z.string().trim().regex(/^0\d{9}$/, 'The phone number must have 10 digits and start with 0.'),
  email: z.string().trim().email('Invalid email format.').max(256, 'Maximum 256 characters.'),
});

export type ProfileValues = z.infer<typeof profileSchema>;

export const registerSchema = profileSchema
  .extend({
    studentCode: z.string().trim().min(1, 'Please enter your student code.').max(30, 'Maximum 30 characters.'),
    password: z
      .string()
      .min(8, 'The password must be at least 8 characters.')
      .regex(/[a-z]/, 'At least one lowercase letter is required.')
      .regex(/[A-Z]/, 'At least one uppercase letter is required.')
      .regex(/\d/, 'At least one digit is required.')
      .regex(/[^a-zA-Z0-9]/, 'At least one special character is required.'),
    confirmPassword: z.string().min(1, 'Please confirm your password.'),
  })
  .refine((values) => values.password === values.confirmPassword, {
    path: ['confirmPassword'],
    message: 'The passwords do not match.',
  });

export type RegisterFormValues = z.infer<typeof registerSchema>;
