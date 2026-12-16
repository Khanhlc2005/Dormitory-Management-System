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

/** BR-02 (Capacity không thấp hơn số hợp đồng chồng nhau lớn nhất từ hôm nay) do server kiểm và báo 409. */
export const roomSchema = () =>
  z.object({
    roomNumber: code,
    floor: integer('Floor must be a whole number from 0 to 100.').min(0, 'Floor must be from 0 to 100.').max(100, 'Floor must be from 0 to 100.'),
    capacity: integer('Capacity must be a whole number from 1 to 20.')
      .min(1, 'BR-01: Capacity must be from 1 to 20.')
      .max(20, 'BR-01: Capacity must be from 1 to 20.'),
    monthlyRentPerPerson: integer('The price must be a whole number in VND.')
      .positive('The price must be greater than 0.')
      .max(999_999_999, 'The maximum price is 999,999,999 VND.'),
    isActive: z.boolean(),
  });

/** Khớp FurnitureValidators.cs (D-100): tên 1..100, số lượng 1..999. */
export const furnitureSchema = z.object({
  name: z.string().trim().min(1, 'Please enter the item name.').max(100, 'Maximum 100 characters.'),
  quantity: integer('Quantity must be a whole number from 1 to 999.')
    .min(1, 'Quantity must be from 1 to 999.')
    .max(999, 'Quantity must be from 1 to 999.'),
  status: z.enum(['Available', 'Broken']),
});

export type BuildingValues = z.infer<typeof buildingSchema>;
export type RoomValues = z.infer<ReturnType<typeof roomSchema>>;
export type FurnitureValues = z.infer<typeof furnitureSchema>;
