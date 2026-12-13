import { z } from 'zod';

// Khớp HousingValidators.cs ở server; server vẫn là nguồn sự thật.
const code = z
  .string()
  .trim()
  .min(1, 'Vui lòng nhập mã.')
  .max(20, 'Tối đa 20 ký tự.')
  .regex(/^[A-Z0-9][A-Z0-9-]*$/, "Chỉ gồm chữ IN HOA, số và dấu '-', bắt đầu bằng chữ hoặc số.");

const integer = (message: string) => z.number({ error: message }).int(message);

export const buildingSchema = z.object({
  code,
  name: z.string().trim().min(1, 'Vui lòng nhập tên tòa nhà.').max(200, 'Tối đa 200 ký tự.'),
  address: z.string().trim().max(500, 'Tối đa 500 ký tự.'),
  isActive: z.boolean(),
});

/** bedCount > 0 khi sửa phòng: Capacity không được nhỏ hơn số giường đang có (BR-02). */
export const roomSchema = (bedCount: number) =>
  z.object({
    roomNumber: code,
    floor: integer('Tầng là số nguyên từ 0 đến 100.').min(0, 'Tầng từ 0 đến 100.').max(100, 'Tầng từ 0 đến 100.'),
    capacity: integer('Capacity là số nguyên từ 1 đến 20.')
      .min(1, 'BR-01: Capacity phải từ 1 đến 20.')
      .max(20, 'BR-01: Capacity phải từ 1 đến 20.')
      .min(bedCount, `BR-02: Phòng đang có ${bedCount} giường, không giảm Capacity xuống thấp hơn.`),
    monthlyRentPerBed: integer('Giá là số nguyên VND.')
      .positive('Giá phải lớn hơn 0.')
      .max(999_999_999, 'Giá tối đa 999.999.999 VND.'),
    isActive: z.boolean(),
  });

export const bedSchema = z.object({
  bedCode: code,
  status: z.enum(['Available', 'Maintenance']),
});

export type BuildingValues = z.infer<typeof buildingSchema>;
export type RoomValues = z.infer<ReturnType<typeof roomSchema>>;
export type BedValues = z.infer<typeof bedSchema>;
