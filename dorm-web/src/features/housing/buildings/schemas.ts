import { z } from 'zod';

// Khớp HousingValidators.cs ở server; server vẫn là nguồn sự thật.
const code = z
  .string()
  .trim()
  .min(1, 'Please enter a code.')
  .max(20, 'Maximum 20 characters.')
  .regex(/^[A-Z0-9][A-Z0-9-]*$/, "Use only uppercase letters, digits and '-', starting with a letter or digit.");

const integer = (message: string) => z.number({ error: message }).int(message);

export const buildingSchema = z.object({
  code,
  name: z.string().trim().min(1, 'Please enter the building name.').max(200, 'Maximum 200 characters.'),
  address: z.string().trim().max(500, 'Maximum 500 characters.'),
  isActive: z.boolean(),
});

/** bedCount > 0 khi sửa phòng: Capacity không được nhỏ hơn số giường đang có (BR-02). */
export const roomSchema = (bedCount: number) =>
  z.object({
    roomNumber: code,
    floor: integer('Floor must be a whole number from 0 to 100.').min(0, 'Floor must be from 0 to 100.').max(100, 'Floor must be from 0 to 100.'),
    capacity: integer('Capacity must be a whole number from 1 to 20.')
      .min(1, 'BR-01: Capacity must be from 1 to 20.')
      .max(20, 'BR-01: Capacity must be from 1 to 20.')
      .min(bedCount, `BR-02: Capacity cannot be lower than the current number of beds (${bedCount}).`),
    monthlyRentPerBed: integer('The price must be a whole number in VND.')
      .positive('The price must be greater than 0.')
      .max(999_999_999, 'The maximum price is 999,999,999 VND.'),
    isActive: z.boolean(),
  });

export const bedSchema = z.object({
  bedCode: code,
  status: z.enum(['Available', 'Maintenance']),
});

export type BuildingValues = z.infer<typeof buildingSchema>;
export type RoomValues = z.infer<ReturnType<typeof roomSchema>>;
export type BedValues = z.infer<typeof bedSchema>;
