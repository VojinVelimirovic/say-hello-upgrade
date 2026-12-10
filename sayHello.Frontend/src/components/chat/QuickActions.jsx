import { BiSolidMessageSquareDots } from "react-icons/bi";
import { FaUsers } from "react-icons/fa";
import { MdBlockFlipped } from "react-icons/md";
import { FaArchive } from "react-icons/fa";
import { useAllArchivedUsers, useArchivedUserCount } from "../User/hooks/useArchivedUser";
import { useEffect } from "react";
import { useAllBlockedUsers, useBlockedUserCount } from "../User/hooks/useBlockedUser";
import { useChat } from "../../context/UserContext";
import CreateGroup from "../Groups/CreateGroup";
import { useAllGroups, useGroupsCount } from "../Groups/hooks/useGroups";
import { useGroup } from "../../context/GroupContext";

function QuickActions() {
  const { user, updatedPartnerOperations, activeView, setActiveView, setUsersToShow } = useChat();
  const { GroupJoinedOrLeft } = useGroup();
  const { ArchivedUser, ArchivedUsersCount } = useArchivedUserCount();
  const { BlockedUser, BlockedUsersCount } = useBlockedUserCount();
  const { Group, GroupsCount } = useGroupsCount();

  const { mutate: getAllArchivedUsers } = useAllArchivedUsers();
  const { mutate: getAllBlockedUsers } = useAllBlockedUsers();
  const { mutate: getAllGroups } = useAllGroups();

  useEffect(() => {
    if (user?.userId) {
      ArchivedUser(user.userId);
      BlockedUser(user.userId);
      Group(user.userId);
    }
  }, [ArchivedUser, BlockedUser, Group, user?.userId, updatedPartnerOperations, GroupJoinedOrLeft]);

  const loadView = (view) => {
    if (view === "archived") {
      getAllArchivedUsers(user.userId, { onSuccess: (data) => setUsersToShow(data) });
    } else if (view === "blocked") {
      getAllBlockedUsers(user.userId, { onSuccess: (data) => setUsersToShow(data) });
    } else if (view === "groups") {
      getAllGroups(user.userId, {
        onSuccess: (data) =>
          setUsersToShow(
            data.map((group) => ({
              username: group.chatPartnerName,
              profilePictureUrl: group.chatPartnerImage,
              userId: group.chatPartnerId,
            }))
          ),
      });
    }
  };

  // After an archive/block/group change, refresh the list that is currently open.
  useEffect(() => {
    loadView(activeView);
  }, [updatedPartnerOperations, GroupJoinedOrLeft]);

  const handleViewClick = (view) => {
    if (view === "chats" || view === activeView) {
      setActiveView("chats");
      return;
    }
    setUsersToShow([]);
    setActiveView(view);
    loadView(view);
  };

  const iconClass = (view) => `${StyledIcon} ${activeView === view ? "text-purple" : ""}`;

  return (
    <div className={StyledContainer}>
      <BiSolidMessageSquareDots
        title="Chats" 
        className={iconClass("chats")}
        onClick={() => handleViewClick("chats")}
      />
      <div className="relative">
        <FaArchive
          title="Archived chats"
          onClick={() => handleViewClick("archived")}
          className={iconClass("archived")}
        />
        {ArchivedUsersCount > 0 && (
          <span className={StyledCount}>{ArchivedUsersCount}</span>
        )}
      </div>
      <div className="relative">
        <MdBlockFlipped
          title="Blocked users"
          onClick={() => handleViewClick("blocked")}
          className={iconClass("blocked")}
        />
        {BlockedUsersCount > 0 && (
          <span className={StyledCount}>{BlockedUsersCount}</span>
        )}
      </div>
      <div className="relative">
        <FaUsers
          title="Groups"
          onClick={() => handleViewClick("groups")}
          className={iconClass("groups")}
        />
        {GroupsCount > 0 && (
          <span className={StyledCount}>{GroupsCount}</span>
        )}
      </div>

      <CreateGroup />
    </div>
  );
}

const StyledContainer =
  "flex gap-10 justify-center p-5 rounded-lg shadow-2xl transition-all duration-300";
const StyledIcon = "text-3xl text-lightText hover:text-purple cursor-pointer";
const StyledCount =
  "absolute top-[-10px] right-[-10px] rounded-full bg-rose-700 flex items-center justify-center text-white w-5 h-5 text-sm";

export default QuickActions;