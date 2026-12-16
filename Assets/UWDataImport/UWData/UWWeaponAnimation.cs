using System.Collections.Generic;

namespace UWDataImport.UWData
{
	public class UWWeaponAnimation
	{
		private Dictionary<AttackTypes, List<UWTexture>> mPowerUpFrames;

		private Dictionary<AttackTypes, List<UWTexture>> mReleaseFrames;

		private UWTexture mReadyFrame;

		private Dictionary<AttackTypes, List<WeaponCoordinate>> mPowerUpCoords;

		private Dictionary<AttackTypes, List<WeaponCoordinate>> mReleaseCoords;

		private WeaponCoordinate mReadyCoord;

		public WeaponTypes WeaponType { get; set; }

		public UWWeaponAnimation(WeaponTypes pWeaponType, List<UWTexture> pWeaponImages, List<WeaponCoordinate> pCoordinates)
		{
			WeaponType = pWeaponType;
			mPowerUpFrames = new Dictionary<AttackTypes, List<UWTexture>>();
			mReleaseFrames = new Dictionary<AttackTypes, List<UWTexture>>();
			mPowerUpCoords = new Dictionary<AttackTypes, List<WeaponCoordinate>>();
			mReleaseCoords = new Dictionary<AttackTypes, List<WeaponCoordinate>>();
			for (int i = 0; i < 3; i++)
			{
				int index = i * 9;
				mPowerUpFrames.Add((AttackTypes)i, pWeaponImages.GetRange(index, 4));
				mPowerUpCoords.Add((AttackTypes)i, pCoordinates.GetRange(index, 4));
				index = i * 9 + 4;
				mReleaseFrames.Add((AttackTypes)i, pWeaponImages.GetRange(index, 5));
				mReleaseCoords.Add((AttackTypes)i, pCoordinates.GetRange(index, 5));
			}
			mReadyFrame = pWeaponImages[27];
			mReadyCoord = pCoordinates[27];
		}

		public UWTexture GetReadyFrame()
		{
			return mReadyFrame;
		}

		public UWTexture GetPowerupFrame(AttackTypes pAttackType, int pFrame)
		{
			if (pFrame > 3)
			{
				pFrame = 3;
			}
			return mPowerUpFrames[pAttackType][pFrame];
		}

		public UWTexture GetReleaseFrame(AttackTypes pAttackType, int pFrame)
		{
			if (pFrame > 4)
			{
				pFrame = 4;
			}
			return mReleaseFrames[pAttackType][pFrame];
		}

		public WeaponCoordinate GetReadyCoord()
		{
			return mReadyCoord;
		}

		public WeaponCoordinate GetPowerupCoord(AttackTypes pAttackType, int pFrame)
		{
			if (pFrame > 3)
			{
				pFrame = 3;
			}
			return mPowerUpCoords[pAttackType][pFrame];
		}

		public WeaponCoordinate GetReleaseCoord(AttackTypes pAttackType, int pFrame)
		{
			if (pFrame > 4)
			{
				pFrame = 4;
			}
			return mReleaseCoords[pAttackType][pFrame];
		}

		public override string ToString()
		{
			return WeaponType.ToString();
		}
	}
}
