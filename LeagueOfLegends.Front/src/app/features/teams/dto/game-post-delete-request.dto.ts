/** The rule and the explanation are asked from anyone but the author, who reads them. */
export interface GamePostDeleteRequestDto {
    publicId: string;
    rule?: string;
    explanation?: string;
}
