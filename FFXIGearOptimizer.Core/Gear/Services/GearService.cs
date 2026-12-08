using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Jobs.Services;

namespace FFXIGearOptimizer.Core.Gear.Services;

public interface IGearService {
    Task<IEnumerable<GearItem>> GetAllEquipment();
    Task<IEnumerable<GearItem>> GetEquipmentBySlot(string slot);
    Task<IEnumerable<GearItem>> GetEquipmentBySlot(string slot, string jobAbbr, PlayerState? playerState = null);
}

public class GearService : IGearService
{
    private readonly IRepository<Weapon> _weaponRepository;
    private readonly IRepository<Shield> _shieldRepository;
    private readonly IRepository<Grip> _gripRepository;
    private readonly IRepository<Ammo> _ammoRepository;
    private readonly IRepository<Ranged> _rangedRepository;
    private readonly IRepository<GearRecords> _headRepository;
    private readonly IRepository<Neck> _neckRepository;
    private readonly IRepository<Earring> _earringRepository;
    private readonly IRepository<Body> _bodyRepository;
    private readonly IRepository<Hands> _handsRepository;
    private readonly IRepository<Ring> _ringRepository;
    private readonly IRepository<Back> _backRepository;
    private readonly IRepository<Waist> _waistRepository;
    private readonly IRepository<Legs> _legsRepository;
    private readonly IRepository<Feet> _feetRepository;
    private readonly ITraitService _traitService;

    public GearService(
        IRepository<Weapon> weaponRepository,
        IRepository<Shield> shieldRepository,
        IRepository<Grip> gripRepository,
        IRepository<Ammo> ammoRepository,
        IRepository<Ranged> rangedRepository,
        IRepository<GearRecords> headRepository,
        IRepository<Neck> neckRepository,
        IRepository<Earring> earringRepository,
        IRepository<Body> bodyRepository,
        IRepository<Hands> handsRepository,
        IRepository<Ring> ringRepository,
        IRepository<Back> backRepository,
        IRepository<Waist> waistRepository,
        IRepository<Legs> legsRepository,
        IRepository<Feet> feetRepository,
        ITraitService traitService
        )
    {
        _weaponRepository = weaponRepository;
        _shieldRepository = shieldRepository;
        _gripRepository = gripRepository;
        _ammoRepository = ammoRepository;
        _rangedRepository = rangedRepository;
        _headRepository = headRepository;
        _neckRepository = neckRepository;
        _earringRepository = earringRepository;
        _bodyRepository = bodyRepository;
        _handsRepository = handsRepository;
        _ringRepository = ringRepository;
        _backRepository = backRepository;
        _waistRepository = waistRepository;
        _legsRepository = legsRepository;
        _feetRepository = feetRepository;
        _traitService = traitService;
    }

    public async Task<IEnumerable<GearItem>> GetAllEquipment()
    {
        var allGear = new List<GearItem>();
        allGear.AddRange(await _weaponRepository.GetAllAsync());
        allGear.AddRange(await _shieldRepository.GetAllAsync());
        allGear.AddRange(await _gripRepository.GetAllAsync());
        allGear.AddRange(await _ammoRepository.GetAllAsync());
        allGear.AddRange(await _rangedRepository.GetAllAsync());
        allGear.AddRange(await _headRepository.GetAllAsync());
        allGear.AddRange(await _neckRepository.GetAllAsync());
        allGear.AddRange(await _earringRepository.GetAllAsync());
        allGear.AddRange(await _bodyRepository.GetAllAsync());
        allGear.AddRange(await _handsRepository.GetAllAsync());
        allGear.AddRange(await _ringRepository.GetAllAsync());
        allGear.AddRange(await _backRepository.GetAllAsync());
        allGear.AddRange(await _waistRepository.GetAllAsync());
        allGear.AddRange(await _legsRepository.GetAllAsync());
        allGear.AddRange(await _feetRepository.GetAllAsync());
        return allGear;
    }

    public async Task<IEnumerable<GearItem>> GetEquipmentBySlot(string slot)
    {
        return await GetEquipmentBySlot(slot, "All");
    }

    public async Task<IEnumerable<GearItem>> GetEquipmentBySlot(string slot, string jobAbbr, PlayerState? playerState = null)
    {
        var items = await GetEquipmentBySlotInternal(slot);
        var normalizedSlot = slot.ToLowerInvariant();

        // Apply ammo filtering based on ranged weapon
        if (normalizedSlot == "ammo" && playerState != null)
        {
            var ranged = playerState.Equipment.GetValueOrDefault("ranged")?.EquippedItem;
            if (ranged != null)
            {
                string rangedType = string.IsNullOrEmpty(ranged.Type) || ranged.Type == "Equipment" ? ranged.SkillType : ranged.Type;
                if (rangedType == "Gun")
                    items = items.Where(i => i.Type == "Bullet" || i.Type == "Ammo" || i.Type == "None");
                else if (rangedType == "Bow")
                    items = items.Where(i => i.Type == "Arrow" || i.Type == "Ammo" || i.Type == "None");
                else if (rangedType == "Crossbow")
                    items = items.Where(i => i.Type == "Bolt" || i.Type == "Ammo" || i.Type == "None");
                else if (rangedType == "Throwing")
                    items = Enumerable.Empty<GearItem>(); // Throwing weapons like boomerangs block the ammo slot
            }
        }
        
        // Apply main/sub restrictions
        if (playerState != null)
        {
            if (normalizedSlot == "main")
            {
                // Grips and Shields and generic Ammo items can NEVER be in main
                items = items.Where(i => i.Type != "Grip" && i.Type != "Shield" && i.Type != "Ammo"
                    && GearCompatibility.CanEquipIn(i, "main"));
            }
            else if (normalizedSlot == "sub")
            {
                // Same rules as the optimizers (GearCompatibility classifies sub weapons by SkillType,
                // since weapons.json leaves "Type" unset for most weapons).
                var main = playerState.Equipment.GetValueOrDefault("main")?.EquippedItem;
                bool hasDualWield = false;
                if (main != null && GearCompatibility.Is1H(main))
                {
                    var traits = await _traitService.GetActiveTraitsAsync(playerState.MainJob, playerState.Level);
                    hasDualWield = traits.Any(t => t.Name == "Dual Wield");
                }
                items = items.Where(i => GearCompatibility.IsWeaponPairValid(main, i, hasDualWield));
            }
        }

        if (string.Equals(jobAbbr, "All", StringComparison.OrdinalIgnoreCase))
        {
            return items;
        }

        var normalizedJob = jobAbbr.ToUpperInvariant();
        return items.Where(i => i.Jobs.Any(j => 
            string.Equals(j, "All", StringComparison.OrdinalIgnoreCase) || 
            string.Equals(j, normalizedJob, StringComparison.OrdinalIgnoreCase)));
    }

    private async Task<IEnumerable<GearItem>> GetEquipmentBySlotInternal(string slot)
    {
        if (string.IsNullOrWhiteSpace(slot)) return await GetAllEquipment();

        return slot.ToLowerInvariant() switch
        {
            "main" => await _weaponRepository.GetAllAsync(),
            "sub" => (await _shieldRepository.GetAllAsync())
                        .Concat((await _gripRepository.GetAllAsync()).Cast<GearItem>())
                        .Concat((await _weaponRepository.GetAllAsync()).Cast<GearItem>()),
            "ranged" => await _rangedRepository.GetAllAsync(),
            "ammo" => await _ammoRepository.GetAllAsync(),
            "head" => await _headRepository.GetAllAsync(),
            "neck" => await _neckRepository.GetAllAsync(),
            "ear1" or "ear2" or "ear" => await _earringRepository.GetAllAsync(),
            "body" => await _bodyRepository.GetAllAsync(),
            "hands" => await _handsRepository.GetAllAsync(),
            "ring1" or "ring2" or "ring" => await _ringRepository.GetAllAsync(),
            "back" => await _backRepository.GetAllAsync(),
            "waist" => await _waistRepository.GetAllAsync(),
            "legs" => await _legsRepository.GetAllAsync(),
            "feet" => await _feetRepository.GetAllAsync(),
            _ => await GetAllEquipment()
        };
    }
}
